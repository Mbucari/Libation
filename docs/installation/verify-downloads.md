# Verifying Downloads

Every [Libation release](https://github.com/LibationOrg/Libation/releases) includes a `SHA256SUMS.txt` file listing the SHA-256 checksum of each attached asset, and an accompanying `SHA256SUMS.txt.asc` signature file. You can use these files to confirm that a download completed without corruption or tampering by [verifying the SHA-256 checksum](#verify-the-sha-256-checksum) and [verifying the checksum signature](#verify-signatures).



A matching checksum confirms the downloaded file matches the published asset will inform . 

## Verify the SHA-256 Checksum

Download `SHA256SUMS.txt` from the same release page as the asset you want to verify, then run one of the commands below from the folder containing both the `SHA256SUMS.txt` file and release asset(s).

A matching checksum alone confirms the downloaded was not corrupted, but the [cryptographic signature must also be verified](#verify-signatures) to prove that the downloads were published by LibationOrg.

### Linux

```bash
sha256sum --check --ignore-missing SHA256SUMS.txt
```

### macOS

If you downloaded every asset from the release into the current folder, verify them all at once:

```bash
shasum -a 256 --check SHA256SUMS.txt
```

Otherwise, compute the hash of the downloaded asset and compare it with the matching line in `SHA256SUMS.txt`:

```bash
shasum -a 256 <asset-file>
```

### Windows

In PowerShell, compute the hash and compare it manually with the matching line in `SHA256SUMS.txt`:

```powershell
Get-FileHash .\<asset-file> -Algorithm SHA256
```

## Verify Signatures

A checksum alone without a signature does not by itself prove who built it. To verify that the release files were build by LibationOrg, verify the signature in the accompanying `SHA256SUMS.txt.asc` file.

### Add the <a href="/LibationOrg_public.asc" target="_blank" rel="noopener">LibationOrg public key</a> to your keyring

_only if it's not already in your keychain_
```bash
gpg --keyserver hkps://keyserver.ubuntu.com --recv-keys AAAAAB3C45093CC0
```
Sign the certificate your key to trust it (optional).
```bash
gpg --lsign-key AAAAAB3C45093CC0
```

### Refresh the key from the keyserver

Do this before every new signature verification to ensure the signing key hasn't been revoked.
```bash
gpg --keyserver hkps://keyserver.ubuntu.com --refresh-keys AAAAAB3C45093CC0
```

### Verify the checksum file signature

```bash
gpg --verify SHA256SUMS.txt.asc SHA256SUMS.txt
```
