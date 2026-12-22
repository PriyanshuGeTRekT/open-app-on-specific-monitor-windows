# Security policy

## Supported versions

| Version | Supported |
|---|---|
| 1.0.x (latest release) | Yes |
| Older builds | No, please update to the latest release |

## Reporting a vulnerability

Please **don't** open a public issue for security problems.
Report them privately through GitHub Security Advisories:
[Report a vulnerability](https://github.com/PriyanshuGeTRekT/open-app-on-specific-monitor-windows/security/advisories/new).

Include what you found, how to reproduce it, and which version you used. You'll get a reply as soon as possible,
and a fix will be released before the details are made public.

MonitorPin has no network access and needs no admin rights. It reads window information, moves windows that match
your rules, and writes only to `%APPDATA%\MonitorPin` (and one `HKCU\...\Run` value if you turn on Start with Windows).
