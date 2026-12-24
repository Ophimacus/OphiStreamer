using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace OphiStreamer.Core;

/// <summary>Snapshot of the laptop's Wi-Fi connection.</summary>
public sealed record WifiState(
    bool HasAdapter,
    bool Connected,
    string? Ssid,
    string? Profile,
    string? Band,
    int Channel,
    int SignalPercent,
    double RxMbps,
    double TxMbps,
    string? Gateway,
    string? LaptopIp,
    bool NameHidden)
{
    public static readonly WifiState None = new(false, false, null, null, null, 0, 0, 0, 0, null, null, false);

    public bool Is5GHz => (Band?.StartsWith("5") ?? false) || (Channel >= 32 && Channel <= 177);

    /// <summary>Radar (DFS) channels can pause or move; 36-48 and 149-165 are safer.</summary>
    public bool IsDfs => Channel >= 52 && Channel <= 144;
}

public static class WifiLink
{
    private static readonly object WlanLock = new();
    private static IntPtr _readHandle = IntPtr.Zero;

    /// <summary>Reads the Wi-Fi link in-process via wlanapi.dll plus the adapter's IP settings.</summary>
    public static WifiState Read()
    {
        var nic = NetworkInterface.GetAllNetworkInterfaces()
            .FirstOrDefault(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 && n.OperationalStatus == OperationalStatus.Up)
            ?? NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);

        string? gateway = null, ip = null;
        if (nic != null)
        {
            var props = nic.GetIPProperties();
            gateway = props.GatewayAddresses.Select(g => g.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)?.ToString();
            ip = props.UnicastAddresses.Select(u => u.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)?.ToString();
        }

        lock (WlanLock)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    if (_readHandle == IntPtr.Zero) _readHandle = WlanNative.Open();
                    var ifaces = WlanNative.Interfaces(_readHandle);
                    if (ifaces.Count == 0) return nic == null ? WifiState.None : new WifiState(true, false, null, null, null, 0, 0, 0, 0, gateway, ip, false);

                    var active = ifaces.FirstOrDefault(i => i.State == WlanNative.StateConnected);
                    if (active == null) return new WifiState(true, false, null, null, null, 0, 0, 0, 0, gateway, ip, false);

                    uint connErr = WlanNative.QueryConnection(_readHandle, active.Guid, out var conn);
                    int channel = WlanNative.Query(_readHandle, active.Guid, WlanNative.OpChannelNumber, out int ch) == 0 && ch > 0 ? ch : 0;
                    string? band = BandFromChannel(channel);
                    bool nameHidden = connErr == WlanNative.ErrorAccessDenied || (connErr == 0 && string.IsNullOrWhiteSpace(conn?.Ssid));

                    return new WifiState(
                        HasAdapter: true,
                        Connected: true,
                        Ssid: conn?.Ssid,
                        Profile: conn?.Profile,
                        Band: band,
                        Channel: channel,
                        SignalPercent: conn?.SignalPercent ?? 0,
                        RxMbps: conn?.RxMbps ?? 0,
                        TxMbps: conn?.TxMbps ?? 0,
                        Gateway: gateway,
                        LaptopIp: ip,
                        // Windows 11 24H2+ returns ERROR_ACCESS_DENIED until location access is on.
                        NameHidden: nameHidden);
                }
                catch
                {
                    ResetHandle();
                }
            }
        }

        return nic == null
            ? WifiState.None
            : new WifiState(true, nic.OperationalStatus == OperationalStatus.Up, null, null, null, 0, 0, 0, 0, gateway, ip, false);
    }

    /// <summary>Asks Windows to (re)connect to a saved Wi-Fi profile right away via wlanapi.dll.</summary>
    public static void Connect(string profile)
    {
        if (string.IsNullOrWhiteSpace(profile)) return;
        lock (WlanLock)
        {
            try
            {
                if (_readHandle == IntPtr.Zero) _readHandle = WlanNative.Open();
                var iface = WlanNative.Interfaces(_readHandle).FirstOrDefault();
                if (iface != null) WlanNative.Connect(_readHandle, iface.Guid, profile);
            }
            catch
            {
                ResetHandle();
            }
        }
    }

    /// <summary>Rejects quotes and control chars before passing a profile name to elevated netsh.</summary>
    public static bool IsSafeProfileName(string? profile) =>
        !string.IsNullOrWhiteSpace(profile)
        && profile.Length <= 255
        && !profile.Any(c => c == '"' || char.IsControl(c));

    /// <summary>
    /// Pins the phone network: connect automatically, never auto-switch to another network mid-game,
    /// and mark it metered so Windows Update stays off it. Needs one admin prompt; false if declined.
    /// </summary>
    public static bool PinProfile(string profile)
    {
        if (!IsSafeProfileName(profile)) return false;
        try
        {
            using var p = Process.Start(new ProcessStartInfo("netsh", $"wlan set profileparameter name=\"{profile}\" connectionmode=auto autoswitch=No cost=Fixed")
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            });
            p?.WaitForExit(10000);
            return p?.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false; // admin prompt declined
        }
    }

    /// <summary>Reads the highest 802.11 standard the driver advertises (call once, not in a loop).</summary>
    public static string? ReadWifiStandard() => ParseWifiStandard(Netsh("wlan show drivers"));

    /// <summary>Parses supported 802.11 standards from "netsh wlan show drivers" lines (language-independent token scan).</summary>
    public static string? ParseWifiStandard(IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            if (!line.Contains("802.11", StringComparison.OrdinalIgnoreCase)) continue;
            if (line.Contains("802.11be", StringComparison.OrdinalIgnoreCase)) return "802.11be";
            if (line.Contains("802.11ax", StringComparison.OrdinalIgnoreCase)) return "802.11ax";
            if (line.Contains("802.11ac", StringComparison.OrdinalIgnoreCase)) return "802.11ac";
            if (line.Contains("802.11n", StringComparison.OrdinalIgnoreCase)) return "802.11n";
            if (line.Contains("802.11g", StringComparison.OrdinalIgnoreCase) || line.Contains("802.11a", StringComparison.OrdinalIgnoreCase))
                return "802.11a/g";
        }
        return null;
    }

    private static string? BandFromChannel(int channel) =>
        channel is >= 1 and <= 14 ? "2.4 GHz"
        : channel is >= 32 and <= 177 ? "5 GHz"
        : null;

    private static void ResetHandle()
    {
        if (_readHandle == IntPtr.Zero) return;
        try { WlanNative.Close(_readHandle); } catch { }
        _readHandle = IntPtr.Zero;
    }

    internal static List<string> Netsh(string args)
    {
        try
        {
            var psi = new ProcessStartInfo("netsh", args)
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var p = Process.Start(psi)!;
            var lines = new List<string>();
            while (p.StandardOutput.ReadLine() is { } l) lines.Add(l);
            p.WaitForExit(5000);
            return lines;
        }
        catch
        {
            return new List<string>();
        }
    }
}
