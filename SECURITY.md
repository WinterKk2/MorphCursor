# Security policy

[English](SECURITY.md) | [简体中文](SECURITY.zh-CN.md)

## Supported version

Security fixes are applied to the latest release.

## Reporting

Do not publish suspected vulnerabilities, signing material, or private user
data in a public issue. Use the repository owner's private security-reporting
channel when it is enabled. Include the affected version, Windows version,
reproduction steps, and the minimum evidence needed to demonstrate impact.

MorphCursor does not inject into applications, bypass anti-cheat systems, or
intercept application input. Reports requesting those behaviors are outside
the project scope.

## Release trust

Every release includes a SHA-256 checksum. GitHub release builds also generate
artifact provenance. Authenticode signing runs only when the repository owner
configures a protected certificate and password as GitHub Actions secrets.
An unsigned local build must not be described as digitally signed.
