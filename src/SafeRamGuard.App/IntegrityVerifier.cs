using System.IO;
using System.Security.Cryptography;

namespace SafeRamGuard.App;

public sealed record IntegrityStatus(bool Verified, bool ChecksumPresent, string Message, string? Sha256);

public static class IntegrityVerifier
{
    public static IntegrityStatus VerifyCurrentExecutable()
    {
        try
        {
            string? exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe))
                return new(false, false, "Executable path is unavailable.", null);

            using var stream = File.OpenRead(exe);
            string hash = Convert.ToHexString(SHA256.HashData(stream));
            string sumsPath = Path.Combine(Path.GetDirectoryName(exe)!, "SHA256SUMS.txt");

            if (!File.Exists(sumsPath))
                return new(false, false, "Checksum file not found. This build cannot be locally verified.", hash);

            string? expected = File.ReadLines(sumsPath)
                .Select(line => line.Trim())
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Where(parts => parts.Length >= 2 && parts[^1].Equals(Path.GetFileName(exe), StringComparison.OrdinalIgnoreCase))
                .Select(parts => parts[0])
                .FirstOrDefault();

            if (string.IsNullOrWhiteSpace(expected))
                return new(false, true, "Checksum file does not contain this executable.", hash);

            bool verified = hash.Equals(expected, StringComparison.OrdinalIgnoreCase);
            return new(verified, true, verified ? "Executable SHA-256 matches the build checksum." : "WARNING: executable SHA-256 does not match the build checksum.", hash);
        }
        catch (Exception ex)
        {
            return new(false, false, $"Integrity check unavailable: {ex.Message}", null);
        }
    }
}
