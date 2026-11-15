Option Strict On
Imports System
Imports Newtonsoft.Json.Linq

Module UpdatePolicyTests
    Private Passed As Integer
    Private Sub Assert(condition As Boolean, label As String)
        If Not condition Then Throw New Exception("FAIL: " & label)
        Passed += 1
    End Sub
    Private Function Parse(value As String) As UltraReleaseVersion
        Dim result As UltraReleaseVersion = Nothing
        Assert(UltraReleaseVersion.TryParse(value, result), "parse " & value)
        Return result
    End Function
    Private Function Fixture(Optional tag As String = "v1.10.0") As JObject
        Return New JObject From {
            {"tag_name", tag}, {"draft", False}, {"prerelease", False},
            {"published_at", "2026-11-15T00:00:00Z"},
            {"html_url", "https://github.com/HuiJui-forge/PCL-Ultra/releases/tag/" & Uri.EscapeDataString(tag)}
        }
    End Function
    Private Function Read(root As JObject) As UltraReleaseInfo
        Dim release As UltraReleaseInfo = Nothing
        Assert(UltraReleasePolicy.TryReadRelease(root.ToString(), release), "accept official release")
        Return release
    End Function
    Private Sub Reject(root As JObject, label As String)
        Dim release As UltraReleaseInfo = Nothing
        Assert(Not UltraReleasePolicy.TryReadRelease(root.ToString(), release), label)
        Assert(release Is Nothing, label & " clears result")
    End Sub
    Sub Main()
        Assert(Parse("v1.10.0").CompareTo(Parse("Ultra 1.9.9")) > 0, "minor numeric comparison")
        Assert(Parse("1.0.10").CompareTo(Parse("v1.0.9")) > 0, "patch numeric comparison")
        Assert(Parse("1.1.0").CompareTo(Parse("Ultra 1.1.0")) = 0, "same version")
        Assert(Parse("v1.1.0+build.999").CompareTo(Parse("1.1.0+build.1")) = 0, "build metadata ignored")
        Assert(Parse("1.1.0-rc.10").CompareTo(Parse("1.1.0-rc.2")) > 0, "numeric prerelease identifiers")
        Assert(Parse("1.1.0").CompareTo(Parse("1.1.0-rc.999")) > 0, "stable follows prerelease")
        Assert(Parse("1.1.0-rc.10000000000000000000").CompareTo(Parse("1.1.0-rc.9999999999999999999")) > 0, "large prerelease number")
        For Each invalid In {Nothing, "", "release 2026.11.15 - v1.0.2", "Ultra 1.0.3 (413)", "1.0", "1.0.0.1", "1.02.0", "-1.0.0", "1.0.0-rc.01", "1.0.0-", "1.0.0+", "999999999999999.0.1"}
            Dim parsed As UltraReleaseVersion = Nothing
            Assert(Not UltraReleaseVersion.TryParse(invalid, parsed), "reject malformed version: " & invalid)
        Next
        Dim root = Fixture(), release = Read(root)
        root("draft") = True : Reject(root, "draft")
        root = Fixture() : root("prerelease") = True : Reject(root, "prerelease flag")
        Reject(Fixture("v2.0.0-beta.3"), "prerelease tag despite false flag")
        root = Fixture() : root.Remove("draft") : Reject(root, "missing status")
        root = Fixture() : root("draft") = "false" : Reject(root, "wrong boolean type")
        root = Fixture() : root("published_at") = JValue.CreateNull() : Reject(root, "unpublished")
        root = Fixture() : root("published_at") = "not a date" : Reject(root, "invalid publication date")
        For Each url In {
            "http://github.com/HuiJui-forge/PCL-Ultra/releases/tag/v1.10.0",
            "https://github.com.evil.example/HuiJui-forge/PCL-Ultra/releases/tag/v1.10.0",
            "https://github.com@evil.example/HuiJui-forge/PCL-Ultra/releases/tag/v1.10.0",
            "https://attacker@github.com/HuiJui-forge/PCL-Ultra/releases/tag/v1.10.0",
            "https://github.com/HuiJui-forge/other/releases/tag/v1.10.0",
            "https://github.com/HuiJui-forge/PCL-Ultra/releases/tag/v9.9.9",
            "https://github.com/HuiJui-forge/PCL-Ultra/releases/latest",
            "https://github.com:8443/HuiJui-forge/PCL-Ultra/releases/tag/v1.10.0",
            "https://github.com/HuiJui-forge/PCL-Ultra/releases/tag/v1.10.0?redirect=evil",
            "https://github.com/HuiJui-forge/PCL-Ultra/releases/tag/v1.10.0#evil",
            "file:///C:/Windows/System32/cmd.exe"}
            root = Fixture() : root("html_url") = url : Reject(root, "unsafe/mismatched release URL")
        Next
        Dim missing As UltraReleaseInfo = Nothing
        Assert(Not UltraReleasePolicy.TryReadRelease("invalid json", missing), "malformed JSON")
        Assert(Not UltraReleasePolicy.TryReadRelease("[]", missing), "wrong JSON root")
        Assert(Not UltraReleasePolicy.TryReadRelease(New String("x"c, 1024 * 1024 + 1), missing), "oversized JSON")
        Dim now = DateTimeOffset.Parse("2026-11-15T12:00:00Z")
        Assert(UltraReleasePolicy.ShouldPrompt(release, "Ultra 1.9.0", False, "", "", DateTimeOffset.MinValue, now), "new release prompts")
        Assert(Not UltraReleasePolicy.ShouldPrompt(release, "Ultra 1.10.0", False, "", "", DateTimeOffset.MinValue, now), "same release suppressed")
        Assert(Not UltraReleasePolicy.ShouldPrompt(release, "Ultra 2.0.0", True, "", "", DateTimeOffset.MinValue, now), "never downgrade")
        Assert(Not UltraReleasePolicy.ShouldPrompt(release, "unknown", True, "", "", DateTimeOffset.MinValue, now), "bad current version")
        Assert(Not UltraReleasePolicy.ShouldPrompt(release, "1.9.0", False, "1.10.0", "", DateTimeOffset.MinValue, now), "skip this version")
        Assert(Not UltraReleasePolicy.ShouldPrompt(release, "1.9.0", False, "", "1.10.0", now.AddHours(24), now), "defer same version")
        Assert(UltraReleasePolicy.ShouldPrompt(release, "1.9.0", False, "", "1.10.0", now, now), "defer expires at boundary")
        Assert(Not UltraReleasePolicy.ShouldPrompt(release, "1.9.0", False, "", "1.10.0", DateTimeOffset.MaxValue, now), "opened version not repeated")
        Assert(UltraReleasePolicy.ShouldPrompt(release, "1.9.0", True, "1.10.0", "1.10.0", DateTimeOffset.MaxValue, now), "manual overrides skip/defer")
        Assert(UltraReleasePolicy.ShouldPrompt(Read(Fixture("v1.11.0")), "1.9.0", False, "1.10.0", "1.10.0", DateTimeOffset.MaxValue, now), "newer version bypasses old dismissal")
        Assert(UltraReleasePolicy.ShouldPrompt(release, "1.10.0-rc.1", False, "", "", DateTimeOffset.MinValue, now), "stable upgrade from rc")
        Assert(Not UltraReleasePolicy.CanCheck(now, now.AddMinutes(-9), DateTimeOffset.MinValue, False), "auto throttled")
        Assert(UltraReleasePolicy.CanCheck(now, now.AddMinutes(-10), DateTimeOffset.MinValue, False), "auto ten minute boundary")
        Assert(Not UltraReleasePolicy.CanCheck(now, now.AddSeconds(-29), DateTimeOffset.MinValue, True), "manual throttled")
        Assert(UltraReleasePolicy.CanCheck(now, now.AddSeconds(-30), DateTimeOffset.MinValue, True), "manual thirty second boundary")
        Assert(Not UltraReleasePolicy.CanCheck(now, now.AddHours(-1), now.AddMinutes(15), True), "manual respects server backoff")
        Assert(Not UltraReleasePolicy.CanCheck(now, now.AddHours(-1), now.AddMinutes(15), False), "auto respects server backoff")
        Assert(UltraReleasePolicy.CanCheck(now, now.AddHours(1), DateTimeOffset.MinValue, False), "recover clock rollback")
        Console.WriteLine("PASS: " & Passed & " version, release-filter, prompt and throttle assertions")
    End Sub
End Module
