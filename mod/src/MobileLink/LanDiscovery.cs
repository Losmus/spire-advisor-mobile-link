using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace SpireAdvisor.MobileLink;

/// <summary>
/// Zero-server-change LAN TCP discovery for upstream SpireAdvisor's advisor_server.py.
/// Scans local private /24 subnets on the target port using the exact length-prefixed JSON "hello"
/// handshake and returns the first host whose reply "server" field starts with "advisor/".
/// </summary>
public static class LanDiscovery
{
    private const int MaxConcurrency = 32;
    private const int ProbeTimeoutMs = 300;
    private static readonly byte[] HelloPacket = BuildHelloPacket();

    /// <summary>
    /// Asynchronously scans local private IPv4 /24 subnets for a running advisor_server.py instance.
    /// Returns the discovered IPv4 address string, or null if none responded.
    /// </summary>
    public static async Task<string?> FindServerAsync(
        int port,
        string? preferredHost = null,
        CancellationToken externalCt = default)
    {
        if (port is < 1 or > 65535)
        {
            return null;
        }

        // Try last-known host first (fast path, ~5–20ms on LAN).
        if (!string.IsNullOrWhiteSpace(preferredHost)
            && !string.Equals(preferredHost.Trim(), "127.0.0.1", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(preferredHost.Trim(), "localhost", StringComparison.OrdinalIgnoreCase))
        {
            string trimmed = preferredHost.Trim();
            if (await ProbeAdvisorAsync(trimmed, port, ProbeTimeoutMs + 150, externalCt).ConfigureAwait(false))
            {
                return trimmed;
            }
        }

        List<string> candidates = BuildCandidateHosts(preferredHost);
        if (candidates.Count == 0)
        {
            return null;
        }

        using CancellationTokenSource foundCts = CancellationTokenSource.CreateLinkedTokenSource(externalCt);
        using SemaphoreSlim gate = new SemaphoreSlim(MaxConcurrency, MaxConcurrency);
        string? foundHost = null;

        List<Task> tasks = new List<Task>(candidates.Count);
        foreach (string ip in candidates)
        {
            string target = ip;
            tasks.Add(Task.Run(async () =>
            {
                if (foundCts.IsCancellationRequested) return;
                bool acquired = false;
                try
                {
                    await gate.WaitAsync(foundCts.Token).ConfigureAwait(false);
                    acquired = true;
                    if (foundCts.IsCancellationRequested) return;

                    if (await ProbeAdvisorAsync(target, port, ProbeTimeoutMs, foundCts.Token).ConfigureAwait(false))
                    {
                        if (Interlocked.CompareExchange(ref foundHost, target, null) == null)
                        {
                            foundCts.Cancel();
                        }
                    }
                }
                catch (OperationCanceledException) { }
                catch { }
                finally
                {
                    if (acquired)
                    {
                        try { gate.Release(); } catch { }
                    }
                }
            }, foundCts.Token));
        }

        try
        {
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        catch { }

        return Volatile.Read(ref foundHost);
    }

    private static List<string> BuildCandidateHosts(string? preferredHost)
    {
        HashSet<string> prefixes = new HashSet<string>(StringComparer.Ordinal);
        HashSet<string> localIps = new HashSet<string>(StringComparer.Ordinal);

        try
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;

                IPInterfaceProperties props;
                try { props = ni.GetIPProperties(); }
                catch { continue; }

                foreach (UnicastIPAddressInformation uni in props.UnicastAddresses)
                {
                    if (uni.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    byte[] b = uni.Address.GetAddressBytes();
                    if (!IsPrivateLanIPv4(b)) continue;

                    localIps.Add(uni.Address.ToString());
                    prefixes.Add($"{b[0]}.{b[1]}.{b[2]}.");
                }
            }
        }
        catch (Exception e)
        {
            Log.Warn("LanDiscovery interface enumeration failed: " + e.Message);
        }

        // Fallback: if preferredHost is a private IPv4 not in an enumerated interface, scan its /24 too.
        if (!string.IsNullOrWhiteSpace(preferredHost)
            && IPAddress.TryParse(preferredHost.Trim(), out IPAddress? prefIp)
            && prefIp.AddressFamily == AddressFamily.InterNetwork)
        {
            byte[] pb = prefIp.GetAddressBytes();
            if (IsPrivateLanIPv4(pb))
            {
                prefixes.Add($"{pb[0]}.{pb[1]}.{pb[2]}.");
            }
        }

        List<string> hosts = new List<string>(prefixes.Count * 254);
        foreach (string prefix in prefixes)
        {
            for (int last = 1; last <= 254; last++)
            {
                string candidate = prefix + last;
                if (!localIps.Contains(candidate))
                {
                    hosts.Add(candidate);
                }
            }
        }
        return hosts;
    }

    private static bool IsPrivateLanIPv4(byte[] b)
    {
        if (b.Length != 4) return false;
        if (b[0] == 10) return true;
        if (b[0] == 192 && b[1] == 168) return true;
        if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;
        return false; // skips 127.*, 169.254.*, 198.18.* (fake-IP VPN tunnels), public IPs
    }

    private static async Task<bool> ProbeAdvisorAsync(string host, int port, int timeoutMs, CancellationToken externalCt)
    {
        using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(externalCt);
        cts.CancelAfter(timeoutMs);
        using TcpClient tcp = new TcpClient { NoDelay = true };
        try
        {
            await tcp.ConnectAsync(host, port, cts.Token).ConfigureAwait(false);
            using NetworkStream stream = tcp.GetStream();
            await stream.WriteAsync(HelloPacket, cts.Token).ConfigureAwait(false);
            await stream.FlushAsync(cts.Token).ConfigureAwait(false);

            byte[] lenBuf = new byte[4];
            if (!await ReadExactAsync(stream, lenBuf, cts.Token).ConfigureAwait(false))
            {
                return false;
            }
            uint jsonLen = BinaryPrimitives.ReadUInt32LittleEndian(lenBuf);
            if (jsonLen == 0 || jsonLen > 1024 * 1024)
            {
                return false;
            }
            byte[] jsonBuf = new byte[jsonLen];
            if (!await ReadExactAsync(stream, jsonBuf, cts.Token).ConfigureAwait(false))
            {
                return false;
            }
            JsonNode? node = JsonNode.Parse(jsonBuf);
            string? serverTag = node?["server"] is JsonValue sv && sv.TryGetValue(out string? st) ? st : null;
            return !string.IsNullOrEmpty(serverTag) && serverTag.StartsWith("advisor/", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static async Task<bool> ReadExactAsync(NetworkStream stream, byte[] buf, CancellationToken ct)
    {
        int offset = 0;
        while (offset < buf.Length)
        {
            int n = await stream.ReadAsync(buf.AsMemory(offset, buf.Length - offset), ct).ConfigureAwait(false);
            if (n <= 0) return false;
            offset += n;
        }
        return true;
    }

    private static byte[] BuildHelloPacket()
    {
        byte[] json = Encoding.UTF8.GetBytes("{\"op\":\"hello\",\"client\":\"SpireAdvisor/probe\"}");
        uint totalPayloadLen = (uint)(4 + json.Length);
        byte[] pkt = new byte[8 + json.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(pkt.AsSpan(0, 4), totalPayloadLen);
        BinaryPrimitives.WriteUInt32LittleEndian(pkt.AsSpan(4, 4), (uint)json.Length);
        Buffer.BlockCopy(json, 0, pkt, 8, json.Length);
        return pkt;
    }
}
