using System.Text.Json.Nodes;
using OphiStreamer.Core;

int passed = 0;
void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
    passed++;
}
void Reject(Action action, string message)
{
    try { action(); }
    catch (InvalidOperationException) { passed++; return; }
    throw new Exception(message);
}

var original = JsonNode.Parse("""
{
  "uuid":"guest-id", "name":"Phone 2", "display_mode":"1920x1080x60", "perm":117448448,
  "enable_legacy_ordering":false, "allow_client_commands":true, "always_use_virtual_display":true,
  "do":[{"cmd":"custom launch", "elevated":true}],
  "undo":[{"cmd":"custom cleanup", "elevated":false}], "connected":false
}
""")!.AsObject();
var unchanged = original.DeepClone();
var guest = CoopGuestPolicy.GuestRecord(original);
Check(JsonNode.DeepEquals(original, unchanged), "Policy mutated original record.");
Check(guest["perm"]!.GetValue<uint>() == 50331904, "Incorrect guest permission mask.");
Check((CoopGuestPolicy.GuestPermissions & (1u << 26)) == 0, "Guest must not have launch/cancel rights.");
Check((CoopGuestPolicy.GuestPermissions & 256) != 0, "Guest controller input missing.");
Check(!guest["always_use_virtual_display"]!.GetValue<bool>(), "Guest should not force another virtual display.");
Check(!guest.ContainsKey("connected"), "Read-only presence was included in update.");
foreach (var key in new[] { "uuid", "name", "display_mode", "enable_legacy_ordering", "allow_client_commands", "do", "undo" })
    Check(JsonNode.DeepEquals(original[key], guest[key]), "Changed preserved guest field " + key);
var restored = CoopGuestPolicy.Restore(guest, original);
Check(JsonNode.DeepEquals(restored, CoopGuestPolicy.ReadRecord(original)), "Restore lost original settings.");
Check(JsonNode.DeepEquals(CoopGuestPolicy.Restore(restored, original), restored), "Restore retry should be idempotent.");
var edited = (JsonObject)guest.DeepClone();
edited["name"] = "Renamed in Apollo";
Reject(() => CoopGuestPolicy.Restore(edited, original), "External edits must prevent automatic restore.");
edited = (JsonObject)guest.DeepClone();
edited["do"] = new JsonArray();
Reject(() => CoopGuestPolicy.Restore(edited, original), "External command edits must not be overwritten.");
var emptyCommands = (JsonObject)original.DeepClone();
emptyCommands.Remove("do"); emptyCommands.Remove("undo");
var normalized = CoopGuestPolicy.ReadRecord(emptyCommands);
Check(normalized["do"] is JsonArray { Count: 0 } && normalized["undo"] is JsonArray { Count: 0 }, "Missing optional commands must normalize to empty arrays.");
var incomplete = (JsonObject)original.DeepClone(); incomplete.Remove("allow_client_commands");
Reject(() => CoopGuestPolicy.GuestRecord(incomplete), "Missing schema fields must fail closed.");
incomplete = (JsonObject)original.DeepClone(); incomplete["perm"] = -1;
Reject(() => CoopGuestPolicy.GuestRecord(incomplete), "Invalid permission value must fail closed.");
var list = JsonNode.Parse("""
{"status":true,"named_certs":[{"uuid":"one","name":"Host phone","connected":true},{"uuid":"two","name":"Guest phone","connected":false}]}
""")!.AsObject();
var clients = CoopGuestPolicy.ReadClients(list);
Check(clients.Count(c => c.Connected) == 1, "Active count must use connected, not paired count.");
Check(clients[1].Name == "Guest phone" && !clients[1].Connected, "Presence/name lost.");
list["named_certs"]![1]!["connected"] = "false";
Reject(() => CoopGuestPolicy.ReadClients(list), "Ambiguous presence must fail closed.");
Reject(() => CoopGuestPolicy.ReadClients(new JsonObject()), "Missing client list must be unknown, not zero.");

// WifiLink safety and Wi-Fi standard checks (Windows 0.4.0)
Check(WifiLink.IsSafeProfileName("Honor X7d 5G"), "Normal SSID must be accepted.");
Check(!WifiLink.IsSafeProfileName("Phone\" & calc"), "Quotes in profile name must be rejected.");
Check(!WifiLink.IsSafeProfileName("Phone\r\nEvil"), "Control chars in profile name must be rejected.");
Check(!WifiLink.IsSafeProfileName("   "), "Blank profile name must be rejected.");
Check(WifiLink.ParseWifiStandard(new[] { "    Radio types supported     : 802.11b 802.11g 802.11n 802.11a 802.11ac 802.11ax" }) == "802.11ax", "Wi-Fi 6 must report 802.11ax.");
Check(WifiLink.ParseWifiStandard(new[] { "    Tipos de radio admitidos  : 802.11a 802.11g 802.11n 802.11ac" }) == "802.11ac", "Localized drivers output must still parse 802.11ac.");
Check(WifiLink.ParseWifiStandard(new[] { "    Radio types supported     : 802.11g 802.11a" }) == "802.11a/g", "Legacy 802.11a/g must be detected.");
var ch36 = new WifiState(true, true, "Hotspot", "Hotspot", "5 GHz", 36, 90, 400, 400, "192.168.43.1", "192.168.43.10", false);
var ch52 = ch36 with { Channel = 52 };
var ch6 = ch36 with { Band = "2.4 GHz", Channel = 6 };
Check(ch36.Is5GHz && !ch36.IsDfs, "Channel 36 must be non-DFS 5 GHz.");
Check(ch52.Is5GHz && ch52.IsDfs, "Channel 52 must be flagged DFS.");
Check(!ch6.Is5GHz && !ch6.IsDfs, "Channel 6 must be 2.4 GHz.");
Console.WriteLine($"PASS: {passed} policy and Windows optimization checks (no host access).");
