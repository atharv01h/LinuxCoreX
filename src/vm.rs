use crate::{Result, run, strings};
use std::{
    fs::File,
    io::Read,
    path::{Path, PathBuf},
};

fn bounded(text: &str, min: u32, max: u32) -> Result<u32> {
    text.parse::<u32>()
        .ok()
        .filter(|n| (min..=max).contains(n))
        .ok_or_else(|| format!("Expected a whole number between {min} and {max}."))
}

fn qemu_tool(name: &str) -> Result<PathBuf> {
    if let Ok(exe) = std::env::current_exe()
        && let Some(dir) = exe.parent()
    {
        let local = dir.join("qemu").join(name);
        if local.is_file() {
            return Ok(local);
        }
    }
    Ok(
        PathBuf::from(std::env::var_os("ProgramFiles").ok_or("Program Files unavailable")?)
            .join("qemu")
            .join(name),
    )
}

fn validate_qcow2_path(disk: &str, must_exist: bool) -> Result<PathBuf> {
    let p = Path::new(disk);
    if !p.is_absolute()
        || p.extension()
            .and_then(|e| e.to_str())
            .is_none_or(|e| !e.eq_ignore_ascii_case("qcow2"))
    {
        return Err("Specify an absolute local .qcow2 file path.".into());
    }
    if must_exist {
        if !p.is_file() {
            return Err("Choose an existing local QCOW2 guest disk.".into());
        }
        let mut header = [0; 20];
        File::open(p)
            .and_then(|mut f| f.read_exact(&mut header))
            .map_err(|e| e.to_string())?;
        if &header[..4] != b"QFI\xfb" || header[8..20] != [0; 12] {
            return Err("Select a standalone QCOW2 image without a backing file.".into());
        }
    } else if p.exists() {
        return Err("Choose a new output .qcow2 filename that does not already exist.".into());
    }
    Ok(p.to_path_buf())
}

fn parse_forward(spec: &str) -> Result<(u16, u16)> {
    let (h, g) = spec.split_once(':').ok_or_else(|| {
        "Port forwarding must use HOST_PORT:GUEST_PORT (e.g. 2222:22).".to_owned()
    })?;
    let host = bounded(h, 1024, 65535)? as u16;
    let guest = bounded(g, 1, 65535)? as u16;
    Ok((host, guest))
}

fn validate_tag(tag: &str) -> Result<&str> {
    if tag.is_empty()
        || tag.starts_with('-')
        || tag.len() > 64
        || !tag
            .chars()
            .all(|c| c.is_ascii_alphanumeric() || "._-".contains(c))
    {
        Err("Snapshot tag must use 1-64 alphanumeric, dot, underscore or hyphen characters.".into())
    } else {
        Ok(tag)
    }
}

fn arguments(
    disk: &str,
    ram: &str,
    cpu: &str,
    net: &str,
    mode: &str,
    tail: &[&str],
) -> Result<Vec<String>> {
    let memory = bounded(ram, 256, 262144)?;
    let cores = bounded(cpu, 1, 128)?;
    let (display, fwds) = match tail.first().copied() {
        Some(s) if !s.contains(':') => (Some(s), &tail[1..]),
        _ => (None, tail),
    };
    let nic = match net {
        "isolated" => {
            if !fwds.is_empty() {
                return Err("Port forwarding requires nat networking mode.".into());
            }
            "none".to_owned()
        }
        "nat" => {
            let mut spec = String::from("user,model=virtio-net-pci");
            for item in fwds {
                let (h, g) = parse_forward(item)?;
                spec.push_str(&format!(",hostfwd=tcp:127.0.0.1:{h}-:{g}"));
            }
            spec
        }
        _ => return Err("Unknown network mode.".into()),
    };
    let mut a = strings(&[
        "-accel",
        "whpx",
        "-m",
        &memory.to_string(),
        "-smp",
        &cores.to_string(),
        "-drive",
        &format!("file={},format=qcow2,if=virtio", disk.replace(',', ",,")),
        "-device",
        "virtio-balloon",
        "-nic",
        &nic,
        "-monitor",
        "none",
        "-serial",
        "stdio",
    ]);
    match mode {
        "temporary" => a.push("-snapshot".into()),
        "persistent" => {}
        _ => return Err("Unknown disk mode.".into()),
    }
    match display {
        None | Some("serial") => a.extend(strings(&["-display", "none"])),
        Some("graphics") => a.extend(strings(&["-display", "gtk"])),
        Some("multimedia") => a.extend(strings(&[
            "-display",
            "gtk",
            "-audiodev",
            "dsound,id=sound",
            "-device",
            "intel-hda",
            "-device",
            "hda-duplex,audiodev=sound",
        ])),
        _ => return Err("Choose serial, graphics or multimedia.".into()),
    }
    Ok(a)
}

pub fn boot(disk: &str, ram: &str, cpu: &str, net: &str, mode: &str, tail: &[&str]) -> Result<i32> {
    validate_qcow2_path(disk, true)?;
    let exe = qemu_tool("qemu-system-x86_64.exe")?;
    let args = arguments(disk, ram, cpu, net, mode, tail)?;
    run(&exe, &args)
}

pub fn create_disk(disk: &str, size_gb: &str) -> Result<i32> {
    validate_qcow2_path(disk, false)?;
    let gb = bounded(size_gb, 1, 2048)?;
    let exe = qemu_tool("qemu-img.exe")?;
    run(
        &exe,
        &strings(&["create", "-f", "qcow2", disk, &format!("{gb}G")]),
    )
}

pub fn info(disk: &str) -> Result<i32> {
    validate_qcow2_path(disk, true)?;
    let exe = qemu_tool("qemu-img.exe")?;
    run(&exe, &strings(&["info", disk]))
}

pub fn check(disk: &str) -> Result<i32> {
    validate_qcow2_path(disk, true)?;
    let exe = qemu_tool("qemu-img.exe")?;
    run(&exe, &strings(&["check", disk]))
}

pub fn snapshot(disk: &str, op: &[&str]) -> Result<i32> {
    validate_qcow2_path(disk, true)?;
    let exe = qemu_tool("qemu-img.exe")?;
    let args = match op {
        ["list"] => strings(&["snapshot", "-l", disk]),
        ["create", tag] => strings(&["snapshot", "-c", validate_tag(tag)?, disk]),
        ["apply", tag] => strings(&["snapshot", "-a", validate_tag(tag)?, disk]),
        ["delete", tag] => strings(&["snapshot", "-d", validate_tag(tag)?, disk]),
        _ => {
            return Err(
                "Usage: linuxcore vm-snapshot QCOW2 list|create TAG|apply TAG|delete TAG".into(),
            );
        }
    };
    run(&exe, &args)
}

pub fn compact(src: &str, dst: &str) -> Result<i32> {
    validate_qcow2_path(src, true)?;
    validate_qcow2_path(dst, false)?;
    let exe = qemu_tool("qemu-img.exe")?;
    run(&exe, &strings(&["convert", "-O", "qcow2", src, dst]))
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn isolated_snapshot_and_balloon() {
        let a = arguments(
            "D:\\VMs\\x,y.qcow2",
            "512",
            "2",
            "isolated",
            "temporary",
            &[],
        )
        .unwrap();
        assert!(a.windows(2).any(|w| w == ["-nic", "none"]));
        assert!(a.windows(2).any(|w| w == ["-accel", "whpx"]));
        assert!(a.windows(2).any(|w| w == ["-device", "virtio-balloon"]));
        assert!(a.iter().any(|s| s.contains("x,,y.qcow2")));
        assert!(a.iter().any(|s| s == "-snapshot"));
    }
    #[test]
    fn nat_loopback_forwarding_and_multimedia() {
        let a = arguments(
            "D:\\VMs\\disk.qcow2",
            "1024",
            "2",
            "nat",
            "persistent",
            &["multimedia", "2222:22", "8080:80"],
        )
        .unwrap();
        assert!(a.windows(2).any(|w| {
            w[0] == "-nic" && w[1] == "user,model=virtio-net-pci,hostfwd=tcp:127.0.0.1:2222-:22,hostfwd=tcp:127.0.0.1:8080-:80"
        }));
        assert!(a.windows(2).any(|w| w == ["-display", "gtk"]));
        assert!(
            a.windows(2)
                .any(|w| w == ["-device", "hda-duplex,audiodev=sound"])
        );
    }
    #[test]
    fn rejects_bad_resources_forwards_and_tags() {
        for (m, c, n, w, tail) in [
            ("1", "2", "nat", "temporary", &[][..]),
            ("512", "0", "nat", "temporary", &[][..]),
            ("512", "2", "tap", "temporary", &[][..]),
            ("512", "2", "nat", "unknown", &[][..]),
            ("512", "2", "isolated", "temporary", &["2222:22"][..]),
            ("512", "2", "nat", "temporary", &["80:80"][..]),
            ("512", "2", "nat", "temporary", &["badmode"][..]),
        ] {
            assert!(arguments("x", m, c, n, w, tail).is_err());
        }
        assert!(validate_tag("clean-v1.0").is_ok());
        assert!(validate_tag("-bad").is_err());
        assert!(validate_tag("a/b").is_err());
    }
}
