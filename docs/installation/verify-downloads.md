# Verifying Downloads

Every [Libation release](https://github.com/LibationOrg/Libation/releases) includes a `SHA256SUMS.txt` file listing the SHA-256 checksum of each attached asset. You can use it to confirm that a download completed without corruption or tampering.

Download `SHA256SUMS.txt` from the same release page as the asset you want to verify, then run one of the commands below from the folder containing both files.

## Linux

```bash
sha256sum --check --ignore-missing SHA256SUMS.txt
```

## macOS

If you downloaded every asset from the release into the current folder, verify them all at once:

```bash
shasum -a 256 --check SHA256SUMS.txt
```

Otherwise, compute the hash of the downloaded asset and compare it with the matching line in `SHA256SUMS.txt`:

```bash
shasum -a 256 <asset-file>
```

## Windows

In PowerShell, compute the hash and compare it manually with the matching line in `SHA256SUMS.txt`:

```powershell
Get-FileHash .\<asset-file> -Algorithm SHA256
```

The manifest is generated automatically by the release workflow. If the release also includes `SHA256SUMS.txt.asc`, import the public key published by the maintainer and verify the detached signature:

```bash
gpg --verify SHA256SUMS.txt.asc SHA256SUMS.txt
```

A matching checksum (and a valid signature, when present) confirms the downloaded file matches the published asset. Without a signature, it does not by itself prove who built it.