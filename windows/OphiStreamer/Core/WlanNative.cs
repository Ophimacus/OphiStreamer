using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace OphiStreamer.Core;

/// <summary>Native Wi-Fi (wlanapi.dll) calls for lag fix, live link reads and fast reconnect.</summary>
internal static class WlanNative
{
    [DllImport("wlanapi.dll")] private static extern uint WlanOpenHandle(uint dwClientVersion, IntPtr pReserved, out uint pdwNegotiatedVersion, out IntPtr phClientHandle);
    [DllImport("wlanapi.dll")] private static extern uint WlanCloseHandle(IntPtr hClientHandle, IntPtr pReserved);
    [DllImport("wlanapi.dll")] private static extern uint WlanEnumInterfaces(IntPtr hClientHandle, IntPtr pReserved, out IntPtr ppInterfaceList);
    [DllImport("wlanapi.dll")] private static extern uint WlanQueryInterface(IntPtr hClientHandle, ref Guid pInterfaceGuid, int opCode, IntPtr pReserved, out uint pdwDataSize, out IntPtr ppData, IntPtr pWlanOpcodeValueType);
    [DllImport("wlanapi.dll")] private static extern uint WlanSetInterface(IntPtr hClientHandle, ref Guid pInterfaceGuid, int opCode, uint dwDataSize, IntPtr pData, IntPtr pReserved);
    [DllImport("wlanapi.dll")] private static extern uint WlanConnect(IntPtr hClientHandle, ref Guid pInterfaceGuid, ref WlanConnectionParameters pConnectionParameters, IntPtr pReserved);
    [DllImport("wlanapi.dll")] private static extern void WlanFreeMemory(IntPtr pMemory);

    public const int OpBackgroundScan = 2;
    public const int OpMediaStreaming = 3;
    public const int OpCurrentConnection = 7;
    public const int OpChannelNumber = 9;
    public const int StateConnected = 1;
    public const uint ErrorAccessDenied = 5;

    private const int ConnectionModeProfile = 0;
    private const int BssTypeAny = 3;

    public sealed record Iface(Guid Guid, string Description, int State);
    public sealed record ConnectionInfo(string? Profile, string? Ssid, int SignalPercent, double RxMbps, double TxMbps);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WlanConnectionParameters
    {
        public int WlanConnectionMode;
        [MarshalAs(UnmanagedType.LPWStr)] public string StrProfile;
        public IntPtr PDot11Ssid;
        public IntPtr PDesiredBssidList;
        public int Dot11BssType;
        public uint DwFlags;
    }

    public static IntPtr Open()
    {
        uint r = WlanOpenHandle(2, IntPtr.Zero, out _, out IntPtr handle);
        if (r != 0) throw new Win32Exception((int)r);
        return handle;
    }

    public static void Close(IntPtr handle)
    {
        if (handle != IntPtr.Zero) WlanCloseHandle(handle, IntPtr.Zero);
    }

    public static List<Iface> Interfaces(IntPtr handle)
    {
        uint r = WlanEnumInterfaces(handle, IntPtr.Zero, out IntPtr list);
        if (r != 0) throw new Win32Exception((int)r);
        try
        {
            // WLAN_INTERFACE_INFO_LIST: DWORD count, DWORD index, then 532-byte entries
            // (GUID 16 + WCHAR[256] 512 + state DWORD 4).
            const int itemSize = 16 + 512 + 4;
            int count = Marshal.ReadInt32(list, 0);
            var result = new List<Iface>();
            for (int i = 0; i < count; i++)
            {
                IntPtr item = IntPtr.Add(list, 8 + i * itemSize);
                var guid = new byte[16];
                Marshal.Copy(item, guid, 0, 16);
                result.Add(new Iface(new Guid(guid), Marshal.PtrToStringUni(IntPtr.Add(item, 16)) ?? "", Marshal.ReadInt32(item, 16 + 512)));
            }
            return result;
        }
        finally { WlanFreeMemory(list); }
    }

    public static uint Query(IntPtr handle, Guid iface, int opcode, out int value)
    {
        value = -1;
        uint r = WlanQueryInterface(handle, ref iface, opcode, IntPtr.Zero, out _, out IntPtr data, IntPtr.Zero);
        if (r == 0)
        {
            value = Marshal.ReadInt32(data);
            WlanFreeMemory(data);
        }
        return r;
    }

    /// <summary>Reads WLAN_CONNECTION_ATTRIBUTES in-process (avoids spawning netsh and works in any OS language).</summary>
    public static uint QueryConnection(IntPtr handle, Guid iface, out ConnectionInfo? info)
    {
        info = null;
        uint r = WlanQueryInterface(handle, ref iface, OpCurrentConnection, IntPtr.Zero, out uint size, out IntPtr data, IntPtr.Zero);
        if (r != 0) return r;
        try
        {
            // WLAN_CONNECTION_ATTRIBUTES offsets (wlanapi.h, ULONG is 32-bit on Windows):
            // 0 isState(4), 4 mode(4), 8 strProfileName(WCHAR[256]=512),
            // 520 association: 520 uSSIDLength(4), 524 ucSSID(32), 556 bssType(4), 560 bssid(6+2 pad),
            // 568 phyType(4), 572 phyIndex(4), 576 signalQuality(4), 580 ulRxRate(4 Kbps), 584 ulTxRate(4 Kbps).
            if (size < 588) return 122; // ERROR_INSUFFICIENT_BUFFER
            var profile = ReadFixedUnicode(IntPtr.Add(data, 8), 256);
            int ssidLen = Math.Clamp(Marshal.ReadInt32(data, 520), 0, 32);
            string? ssid = null;
            if (ssidLen > 0)
            {
                var ssidBytes = new byte[ssidLen];
                Marshal.Copy(IntPtr.Add(data, 524), ssidBytes, 0, ssidLen);
                ssid = Encoding.UTF8.GetString(ssidBytes);
            }
            int signal = Math.Clamp(Marshal.ReadInt32(data, 576), 0, 100);
            double rxMbps = unchecked((uint)Marshal.ReadInt32(data, 580)) / 1000.0;
            double txMbps = unchecked((uint)Marshal.ReadInt32(data, 584)) / 1000.0;
            info = new ConnectionInfo(
                string.IsNullOrWhiteSpace(profile) ? null : profile,
                string.IsNullOrWhiteSpace(ssid) ? null : ssid,
                signal,
                rxMbps,
                txMbps);
            return 0;
        }
        finally { WlanFreeMemory(data); }
    }

    public static uint Connect(IntPtr handle, Guid iface, string profile)
    {
        var p = new WlanConnectionParameters
        {
            WlanConnectionMode = ConnectionModeProfile,
            StrProfile = profile,
            Dot11BssType = BssTypeAny,
        };
        return WlanConnect(handle, ref iface, ref p, IntPtr.Zero);
    }

    public static uint Set(IntPtr handle, Guid iface, int opcode, int value)
    {
        IntPtr data = Marshal.AllocHGlobal(4);
        try
        {
            Marshal.WriteInt32(data, value);
            return WlanSetInterface(handle, ref iface, opcode, 4, data, IntPtr.Zero);
        }
        finally { Marshal.FreeHGlobal(data); }
    }

    private static string ReadFixedUnicode(IntPtr ptr, int maxChars)
    {
        var text = Marshal.PtrToStringUni(ptr, maxChars) ?? "";
        int nul = text.IndexOf('\0');
        return nul >= 0 ? text[..nul] : text;
    }
}
