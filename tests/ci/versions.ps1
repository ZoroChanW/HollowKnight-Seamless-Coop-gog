# Compile the actual production comparator without the game or a signing key.
$ErrorActionPreference = 'Stop'
$versionCode = Get-Content -LiteralPath (Join-Path $PSScriptRoot '../../tooling/player/ReleaseVersion.cs') -Raw
$checks = @'
public static class VersionChecks {
    public static int Run() {
        var versions = new[] {
            "0.5.0-alpha", "0.5.0-alpha.1", "0.5.0-alpha.beta", "0.5.0-rc.9",
            "0.5.0-rc.10", "0.5.0-rc.24", "0.5.0-rc.25", "0.5.0", "0.5.1", "0.10.0", "1.0.0"
        };
        for (var i = 0; i < versions.Length; i++)
            for (var j = 0; j < versions.Length; j++)
                if (Math.Sign(ReleaseVersion.Compare(versions[i] + "+build.1", versions[j])) != Math.Sign(i - j))
                    throw new Exception(versions[i] + " vs " + versions[j]);
        foreach (var bad in new[] { "0.5", "00.5.1", "0.5.0-rc.01", "0.5.0-rc..2", "v0.5.0" }) {
            try { ReleaseVersion.Parse(bad); }
            catch (FormatException) { continue; }
            throw new Exception("Accepted invalid version " + bad);
        }
        return versions.Length * versions.Length;
    }
}
'@
Add-Type -TypeDefinition ($versionCode + [Environment]::NewLine + $checks)
$count = [SeamlessCoop.Setup.VersionChecks]::Run()
Write-Output "PASS $count comparisons and 5 invalid versions"
