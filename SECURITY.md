# Security policy

## Supported versions
Security fixes are made for the latest released version.

## Reporting a vulnerability
**Please do not open a public issue.** Use GitHub's private reporting:
**Security → Report a vulnerability** on this repository, or email jainsomil2006@gmail.com.

Include what you found, how to reproduce it, and the version and operating system. You will get an acknowledgement
within a few days. Please allow reasonable time for a fix before disclosing publicly.

## What is in scope
MusicTerm is local-first. Things worth reporting include: reading or writing files outside the folders you chose,
unsafe handling of crafted `.lrc` / `.srt` / `.m3u8` / audio files, the local control pipe accepting commands from
other users, and any unexpected network traffic (the only intended network feature is the optional AI mix talking to
the Ollama address you configure).
