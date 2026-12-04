# Security

Use the host and guest under normal user accounts. Enter credentials only in the platform's interactive terminal or native prompt. Treat guest executables and imported images as code with the user's privileges. WSL Windows drive mounts and interop make the primary distribution unsuitable for untrusted workloads. Use vendor-verified images. Preserve SSH host-key checking. Report sensitive issues through the repository owner's private security advisory channel once available. Never include a private key, personal diagnostic capture or memory dump in an issue.
