use std::{
    env, io,
    path::{Path, PathBuf},
    process::{Command, ExitCode},
};

mod distribution;
mod profile;
mod vm;

type Result<T> = std::result::Result<T, String>;

fn windows_dir() -> Result<PathBuf> {
    // GetSystemDirectoryW avoids the working directory and user PATH for OS binaries.
    #[link(name = "kernel32")]
    unsafe extern "system" {
        fn GetSystemDirectoryW(buffer: *mut u16, size: u32) -> u32;
    }
    let mut buf = [0u16; 32768];
    let n = unsafe { GetSystemDirectoryW(buf.as_mut_ptr(), buf.len() as u32) } as usize;
    if n == 0 || n >= buf.len() {
        return Err(io::Error::last_os_error().to_string());
    }
    use std::os::windows::ffi::OsStringExt;
    Ok(std::ffi::OsString::from_wide(&buf[..n]).into())
}

fn run(program: &Path, args: &[String]) -> Result<i32> {
    Command::new(program)
        .args(args)
        .env("WSL_UTF8", "1")
        .status()
        .map(|s| s.code().unwrap_or(1))
        .map_err(|e| format!("Cannot launch {}: {e}", program.display()))
}

fn run_text(program: &Path, args: &[String]) -> Result<i32> {
    use std::io::Write;
    let o = Command::new(program)
        .args(args)
        .env("WSL_UTF8", "1")
        .output()
        .map_err(|e| format!("Cannot launch {}: {e}", program.display()))?;
    let out = decode(&o.stdout);
    let err = decode(&o.stderr);
    if !out.is_empty() {
        let _ = io::stdout().write_all(out.as_bytes());
    }
    if !err.is_empty() {
        let _ = io::stderr().write_all(err.as_bytes());
    }
    Ok(o.status.code().unwrap_or(1))
}

fn strings(parts: &[&str]) -> Vec<String> {
    parts.iter().map(|s| s.to_string()).collect()
}

fn name(value: &str) -> Result<&str> {
    if value.is_empty()
        || value.starts_with('-')
        || value.trim() != value
        || value
            .chars()
            .any(|c| c.is_control() || matches!(c, '/' | '\\' | ':'))
    {
        Err("Enter a distribution name.".into())
    } else {
        Ok(value)
    }
}

fn validate_disk_size(size: &str) -> Result<&str> {
    let digits = size
        .strip_suffix("GB")
        .or_else(|| size.strip_suffix("MB"))
        .ok_or_else(|| "Enter a disk size like 64GB or 32768MB.".to_owned())?;
    let val = digits
        .parse::<u64>()
        .ok()
        .filter(|n| *n > 0)
        .ok_or_else(|| "Enter a positive whole disk size with MB or GB.".to_owned())?;
    if (size.ends_with("GB") && val > 4096) || (size.ends_with("MB") && val > 4194304) {
        return Err("Disk size exceeds the 4096 GB safety bound.".into());
    }
    Ok(size)
}

fn validate_target_dir(path: &str) -> Result<&str> {
    let p = Path::new(path);
    if !p.is_absolute() || path.chars().any(char::is_control) {
        return Err("Specify an absolute directory path.".into());
    }
    Ok(path)
}

fn validate_vhd(path: &str) -> Result<&str> {
    let p = Path::new(path);
    if !p.is_absolute()
        || !p.is_file()
        || p.extension()
            .and_then(|e| e.to_str())
            .is_none_or(|e| !e.eq_ignore_ascii_case("vhd") && !e.eq_ignore_ascii_case("vhdx"))
    {
        return Err("Select an existing absolute .vhd or .vhdx virtual disk file.".into());
    }
    Ok(path)
}

fn decode(bytes: &[u8]) -> String {
    let sample = bytes.as_chunks::<2>().0.iter().take(32);
    let pairs = sample.clone().count();
    let odd_nuls = sample.filter(|p| p[0] != 0 && p[1] == 0).count();
    let text = if bytes.starts_with(&[0xff, 0xfe])
        || (!bytes.starts_with(&[0xfe, 0xff]) && pairs >= 2 && odd_nuls * 2 >= pairs)
    {
        let units: Vec<_> = bytes
            .as_chunks::<2>()
            .0
            .iter()
            .map(|p| u16::from_le_bytes([p[0], p[1]]))
            .collect();
        String::from_utf16_lossy(&units)
    } else {
        String::from_utf8_lossy(bytes).into_owned()
    };
    text.trim_start_matches('\u{feff}').replace('\0', "")
}

fn version_in_table(raw: &str, distro: &str) -> Option<u8> {
    raw.lines().find_map(|line| {
        let line = line.trim_start().trim_start_matches('*').trim();
        let (left, version) = line.rsplit_once(char::is_whitespace)?;
        let (registered, _state) = left.trim_end().rsplit_once(char::is_whitespace)?;
        registered
            .trim_end()
            .eq_ignore_ascii_case(distro)
            .then(|| version.parse().ok())
            .flatten()
    })
}

fn require_guest(wsl: &Path, distro: &str) -> Result<()> {
    name(distro)?;
    let o = Command::new(wsl)
        .args(["--list", "--verbose"])
        .env("WSL_UTF8", "1")
        .output()
        .map_err(|e| format!("WSL discovery: {e}"))?;
    let raw = decode(&o.stdout);
    if !o.status.success() {
        return Err(format!("{raw}{}", decode(&o.stderr)));
    }
    match version_in_table(&raw, distro) {
        Some(2) => Ok(()),
        Some(1) => Err(format!("{distro} uses WSL 1. Select a WSL 2 environment.")),
        _ => Err(format!(
            "Could not verify {distro} as a registered WSL 2 environment.\n{raw}"
        )),
    }
}

fn validate_ssh(target: &str) -> Result<()> {
    if target.is_empty()
        || target.starts_with('-')
        || !target
            .chars()
            .all(|c| c.is_ascii_alphanumeric() || "@.:-_%[]".contains(c))
    {
        Err("Enter an SSH config alias, hostname or user@host.".into())
    } else {
        Ok(())
    }
}

fn dispatch(args: &[String]) -> Result<i32> {
    let a: Vec<&str> = args.iter().map(String::as_str).collect();
    if let ["version"] = a.as_slice() {
        println!("LinuxCore X {}", env!("CARGO_PKG_VERSION"));
        return Ok(0);
    }
    if let ["profile", rest @ ..] = a.as_slice() {
        return profile::dispatch(rest);
    }
    let sys = windows_dir()?;
    let wsl = sys.join("wsl.exe");
    match a.as_slice() {
        ["status"] => run_text(&wsl, &strings(&["--version"])),
        ["list"] => run_text(&wsl, &strings(&["--list", "--verbose"])),
        ["catalog"] => run_text(&wsl, &strings(&["--list", "--online"])),
        ["install", d] => run(
            &wsl,
            &strings(&["--install", "-d", name(d)?, "--version", "2", "--no-launch"]),
        ),
        ["install", d, loc] => {
            std::fs::create_dir_all(validate_target_dir(loc)?)
                .map_err(|e| format!("Cannot create install folder: {e}"))?;
            run(
                &wsl,
                &strings(&[
                    "--install",
                    "-d",
                    name(d)?,
                    "--version",
                    "2",
                    "--no-launch",
                    "--location",
                    loc,
                ]),
            )
        }
        ["move", d, loc] => {
            require_guest(&wsl, d)?;
            std::fs::create_dir_all(validate_target_dir(loc)?)
                .map_err(|e| format!("Cannot create destination folder: {e}"))?;
            let _ = run(&wsl, &strings(&["--terminate", d]));
            run(&wsl, &strings(&["--manage", d, "--move", loc]))
        }
        ["backup", d, file] => distribution::backup(&wsl, d, file),
        ["restore", d, folder, file] => distribution::restore(&wsl, d, folder, file),
        ["clone", source, new, folder] => distribution::clone_guest(&wsl, source, new, folder),
        ["remove", d, confirmation] if d == confirmation => {
            require_guest(&wsl, d)?;
            run_text(&wsl, &strings(&["--unregister", d]))
        }
        ["stop", d] => {
            require_guest(&wsl, d)?;
            run_text(&wsl, &strings(&["--terminate", d]))
        }
        ["shutdown"] => run_text(&wsl, &strings(&["--shutdown"])),
        ["default", d] => {
            require_guest(&wsl, d)?;
            run_text(&wsl, &strings(&["--set-default", d]))
        }
        ["sparse", d, mode @ ("true" | "false")] => {
            require_guest(&wsl, d)?;
            run_text(&wsl, &strings(&["--manage", d, "--set-sparse", mode]))
        }
        ["compact", d] => {
            require_guest(&wsl, d)?;
            run(&wsl, &strings(&["--manage", d, "--compact"]))
        }
        ["resize", d, size] => {
            require_guest(&wsl, d)?;
            run(
                &wsl,
                &strings(&["--manage", d, "--resize", validate_disk_size(size)?]),
            )
        }
        ["mount-vhd", path] => run_text(&wsl, &strings(&["--mount", validate_vhd(path)?, "--vhd"])),
        ["unmount-vhd"] => run_text(&wsl, &strings(&["--unmount"])),
        ["unmount-vhd", path] => run_text(&wsl, &strings(&["--unmount", path])),
        ["shell", d] | ["exec", d, ..] | ["root", d] => {
            require_guest(&wsl, d)?;
            let mut cmd = strings(&["--distribution", d, "--cd", "~"]);
            if a[0] == "root" {
                cmd.extend(strings(&["--user", "root"]));
            }
            if a[0] == "exec" {
                if a.len() == 2 {
                    return Err("Specify a Linux executable and optional arguments.".into());
                }
                cmd.push("--exec".into());
                cmd.extend_from_slice(&args[2..]);
            }
            run(&wsl, &cmd)
        }
        ["user", d, u] => {
            require_guest(&wsl, d)?;
            if u.is_empty() || u.starts_with('-') {
                return Err("Enter a Linux username.".into());
            }
            run_text(&wsl, &strings(&["--manage", d, "--set-default-user", u]))
        }
        ["ssh", target] | ["sftp", target] | ["ssh", target, _] | ["sftp", target, _] => {
            validate_ssh(target)?;
            let exe = sys.join("OpenSSH").join(format!("{}.exe", a[0]));
            let mut options = Vec::new();
            if let Some(config) = a.get(2) {
                if !Path::new(config).is_file() {
                    return Err("Select an existing trusted OpenSSH config file.".into());
                }
                options.extend(strings(&["-F", config]));
            }
            options.push((*target).to_owned());
            run(&exe, &options)
        }
        ["vm", disk, ram, cpu, net, mode, tail @ ..] => {
            vm::boot(disk, ram, cpu, net, mode, tail)
        }
        ["vm-create", disk, gb] => vm::create_disk(disk, gb),
        ["vm-info", disk] => vm::info(disk),
        ["vm-check", disk] => vm::check(disk),
        ["vm-snapshot", disk, op @ ..] => vm::snapshot(disk, op),
        ["vm-compact", src, dst] => vm::compact(src, dst),
        _ => Err("Usage: linuxcore version | status | list | catalog | install DISTRO | shell DISTRO | root DISTRO | exec DISTRO EXE [ARGS...] | backup DISTRO TAR | restore NEWNAME NEWDIR TAR | clone DISTRO NEWNAME NEWDIR | remove DISTRO TYPED_NAME | stop DISTRO | shutdown | default DISTRO | sparse DISTRO true|false | compact DISTRO | resize DISTRO SIZE | mount-vhd VHD | unmount-vhd [VHD] | profile show|apply ... | user DISTRO USER | ssh TARGET [CONFIG] | sftp TARGET [CONFIG] | vm QCOW2 MIB CPUS isolated|nat temporary|persistent [serial|graphics|multimedia] [HOST:GUEST...] | vm-create QCOW2 GB | vm-info QCOW2 | vm-check QCOW2 | vm-snapshot QCOW2 ... | vm-compact SRC DST".into()),
    }
}

fn load_session_args(arg: &str) -> Result<Vec<String>> {
    let path = Path::new(arg.strip_prefix('@').ok_or("Invalid session file")?);
    let data = std::fs::read(path).map_err(|e| format!("Cannot read session args: {e}"))?;
    let _ = std::fs::remove_file(path);
    parse_nul_args(&data)
}

fn parse_nul_args(data: &[u8]) -> Result<Vec<String>> {
    let text = String::from_utf8(data.to_vec())
        .map_err(|_| "Session argument file must be valid UTF-8.".to_owned())?;
    let trimmed = text.strip_suffix('\0').unwrap_or(&text);
    if trimmed.is_empty() {
        return Err("Session argument file is empty.".into());
    }
    Ok(trimmed.split('\0').map(str::to_owned).collect())
}

fn main() -> ExitCode {
    let raw: Vec<String> = env::args().skip(1).collect();
    let args = match raw.as_slice() {
        [single] if single.starts_with('@') => match load_session_args(single) {
            Ok(loaded) => loaded,
            Err(e) => {
                eprintln!("{e}");
                return ExitCode::from(2);
            }
        },
        _ => raw,
    };
    match dispatch(&args) {
        Ok(code) => std::process::exit(code),
        Err(e) => {
            eprintln!("{e}");
            ExitCode::from(2)
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn exact_name_and_version() {
        let t = "  NAME             STATE           VERSION\r\n* Dev Tools        Stopped         2\r\n  Debian           Running         1\r\n";
        assert_eq!(version_in_table(t, "dev tools"), Some(2));
        assert_eq!(version_in_table(t, "Dev"), None);
        assert_eq!(version_in_table(t, "DEBIAN"), Some(1));
    }
    #[test]
    fn unicode_output() {
        let s = "* Débian   Stopped   2\r\n";
        assert_eq!(decode(s.as_bytes()), s);
        assert_eq!(decode(b"I\0n\0v\0a\0l\0i\0d\0\r\0\n\0"), "Invalid\r\n");
        assert_eq!(decode(b"Bad\0Line"), "BadLine");
        assert_eq!(
            decode(
                &s.encode_utf16()
                    .flat_map(u16::to_le_bytes)
                    .collect::<Vec<_>>()
            ),
            s
        );
    }
    #[test]
    fn reject_options_and_paths() {
        for d in ["", "-d", "x\\root", "../x", "a\nb", " name"] {
            assert!(name(d).is_err());
        }
        assert!(name("Dev Box").is_ok());
        for h in ["-F", "a b", "foo\nx", ""] {
            assert!(validate_ssh(h).is_err());
        }
        for h in ["devbox", "user@box.local", "2001:db8::2"] {
            assert!(validate_ssh(h).is_ok());
        }
        assert!(validate_disk_size("64GB").is_ok());
        assert!(validate_disk_size("512MB").is_ok());
        for bad in ["0GB", "64G", "9999GB", "-5GB", "abc"] {
            assert!(validate_disk_size(bad).is_err());
        }
        let parsed = parse_nul_args(b"exec\0Debian\0sh\0-c\0a;b\nc\0").unwrap();
        assert_eq!(parsed, vec!["exec", "Debian", "sh", "-c", "a;b\nc"]);
        assert!(parse_nul_args(b"").is_err());
    }
}
