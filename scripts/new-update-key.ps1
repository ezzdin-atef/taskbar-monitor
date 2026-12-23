#requires -Version 7
# Makes the key pair that proves an update comes from you. Needed once, not for every release.
# The public key is built into the app. The private key signs releases and must never be committed.
# Copies of the app only accept updates signed with the key they were built with, so replacing the
# key, or losing the private one, means that everyone has to install the next version by hand.
param(
    [string]$PrivateKey = (Join-Path $HOME '.taskbar-monitor/update-key.pem'),
    [string]$PublicKey = (Join-Path (Split-Path $PSScriptRoot) 'assets/update-key.xml')
)
$ErrorActionPreference = 'Stop'
foreach ($file in $PrivateKey, $PublicKey) {
    if (Test-Path $file) { throw "$file already exists. Nothing was changed." }
}
$null = New-Item -ItemType Directory -Force (Split-Path $PrivateKey)
$rsa = [Security.Cryptography.RSA]::Create(3072)
try {
    Set-Content $PrivateKey $rsa.ExportPkcs8PrivateKeyPem()
    Set-Content $PublicKey $rsa.ToXmlString($false) # the format .NET Framework can read
}
finally { $rsa.Dispose() }
Write-Host "Private key: $PrivateKey (keep a backup somewhere safe)"
Write-Host "Public key:  $PublicKey"
