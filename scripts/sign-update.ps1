#requires -Version 7
# Signs a release's SHA256SUMS.txt, which covers every file in it, and writes SHA256SUMS.txt.sig.
# The private key comes from the UPDATE_SIGNING_KEY environment variable, a secret in the GitHub pipeline.
param(
    [Parameter(Mandatory)][string]$File,
    [string]$PublicKey = (Join-Path (Split-Path $PSScriptRoot) 'assets/update-key.xml')
)
$ErrorActionPreference = 'Stop'
if (-not $env:UPDATE_SIGNING_KEY) { throw 'UPDATE_SIGNING_KEY is not set, so the update cannot be signed.' }
$File = (Resolve-Path $File).Path
$data = [IO.File]::ReadAllBytes($File)
$sha256 = [Security.Cryptography.HashAlgorithmName]::SHA256
$padding = [Security.Cryptography.RSASignaturePadding]::Pkcs1
$private = [Security.Cryptography.RSA]::Create()
$public = [Security.Cryptography.RSA]::Create()
try {
    $private.ImportFromPem($env:UPDATE_SIGNING_KEY)
    $signature = $private.SignData($data, $sha256, $padding)
    # With the wrong key, every copy of the app would refuse the release.
    $public.FromXmlString((Get-Content $PublicKey -Raw))
    if (-not $public.VerifyData($data, $signature, $sha256, $padding)) {
        throw "UPDATE_SIGNING_KEY does not belong to $PublicKey."
    }
}
finally { $private.Dispose(); $public.Dispose() }
[IO.File]::WriteAllBytes("$File.sig", $signature)
Write-Host "Signed $File"
