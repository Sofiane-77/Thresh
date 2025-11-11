# Security Policy

## Supported Versions

Thresh is under active development. Security fixes are applied to the latest code on `main` first.

| Version | Supported |
| ------- | --------- |
| Latest (`main`) | ✅ |
| Older releases | ⚠️ Best effort |

## Reporting a Vulnerability

If you believe you found a security issue, please report it privately.

- Create a **private security advisory** on GitHub (preferred), or
- Contact the maintainer through GitHub with a clear report

Please include:

1. A clear description of the issue
2. Impact and potential attack scenario
3. Reproduction steps or proof-of-concept
4. Affected versions/commits
5. Suggested mitigation (if available)

## Disclosure Process

- We will acknowledge receipt as quickly as possible.
- We will investigate and assess severity.
- We will prepare and publish a fix.
- We will coordinate disclosure timing with the reporter when possible.

## Scope Notes

Thresh communicates with local League Client services and may allow loopback-scoped self-signed certificate behavior by design. Any security report should clearly distinguish intended local trust model behavior from vulnerabilities.
