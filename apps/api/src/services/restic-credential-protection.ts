import { execFile } from "node:child_process";
import { createHash } from "node:crypto";
import path from "node:path";
import { DomainError } from "./domain-errors.js";

const maxPasswordBytes = 1024;
const maxProtectedBytes = 4096;
const unavailable = () => new DomainError(409, "BACKUP_CREDENTIAL_UNAVAILABLE",
  "The restic credential could not be used.", "restic-credential-protection-failed");

function validPassword(value: Buffer): boolean {
  return value.length > 0 && value.length <= maxPasswordBytes &&
    !value.includes(0) && !value.includes(10) && !value.includes(13);
}

/** Byte-only DPAPI transport. Pass the password through stdin and never include
 * it in command arguments, script text, environment variables or errors. */
async function transform(method: "Protect" | "Unprotect", repositoryId: string, value: Buffer): Promise<Buffer> {
  if (process.platform !== "win32" || !/^[a-f0-9]{64}$/u.test(repositoryId) || !Buffer.isBuffer(value) ||
      (method === "Protect" ? !validPassword(value) : !value.length || value.length > maxProtectedBytes)) throw unavailable();

  const entropy = createHash("sha256").update("lt-restic-credential-v1\0").update(repositoryId).digest();
  const input = Buffer.concat([entropy, value]);
  const script = `
$ErrorActionPreference = 'Stop'
$data = $body = $entropy = $result = $null
try {
  Add-Type -AssemblyName System.Security
  $inputStream = [Console]::OpenStandardInput()
  $data = [byte[]]::new(${32 + maxProtectedBytes + 1})
  $length = 0
  while ($length -lt $data.Length) {
    $count = $inputStream.Read($data, $length, ($data.Length - $length))
    if ($count -eq 0) { break }
    $length += $count
  }
  if ($length -le 32 -or $length -gt ${32 + maxProtectedBytes}) { exit 1 }
  $entropy = [byte[]]::new(32)
  $body = [byte[]]::new($length - 32)
  [Array]::Copy($data, 0, $entropy, 0, 32)
  [Array]::Copy($data, 32, $body, 0, $body.Length)
  $result = [Security.Cryptography.ProtectedData]::${method}($body, $entropy, [Security.Cryptography.DataProtectionScope]::CurrentUser)
  $output = [Console]::OpenStandardOutput()
  $output.Write($result, 0, $result.Length)
  $output.Flush()
} catch { exit 1 }
finally {
  foreach ($bytes in @($data, $body, $entropy, $result)) {
    if ($null -ne $bytes) { [Array]::Clear($bytes, 0, $bytes.Length) }
  }
}`;
  try {
    const executable = path.join(process.env.SystemRoot ?? "C:\\Windows", "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
    return await new Promise<Buffer>((resolve, reject) => {
      let inputFailed = false;
      const child = execFile(executable, ["-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand", Buffer.from(script, "utf16le").toString("base64")],
        { shell: false, windowsHide: true, encoding: "buffer", timeout: 15_000, maxBuffer: maxProtectedBytes },
        (error, stdout, stderr) => {
          stderr.fill(0);
          if (error || inputFailed || !stdout.length || (method === "Unprotect" && !validPassword(stdout))) {
            stdout.fill(0);
            reject(unavailable());
          } else resolve(stdout);
        });
      child.stdin!.on("error", () => { inputFailed = true; });
      child.stdin!.end(input);
    });
  } catch { throw unavailable(); }
  finally { input.fill(0); }
}

/** The caller owns the returned buffer and must zero it after use. The sealed
 * output can be persisted only with the registered repository binding. */
export function protectResticCredential(repositoryId: string, password: Buffer): Promise<Buffer> {
  return transform("Protect", repositoryId, password);
}

export function unprotectResticCredential(repositoryId: string, sealed: Buffer): Promise<Buffer> {
  return transform("Unprotect", repositoryId, sealed);
}
