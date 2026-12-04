use crate::Result;
use std::{
    env, fs,
    path::{Path, PathBuf},
};

fn wslconfig_path() -> Result<PathBuf> {
    let home = env::var_os("USERPROFILE").ok_or("USERPROFILE unavailable")?;
    Ok(PathBuf::from(home).join(".wslconfig"))
}

fn bounded(text: &str, min: u32, max: u32) -> Result<u32> {
    text.parse::<u32>()
        .ok()
        .filter(|n| (min..=max).contains(n))
        .ok_or_else(|| format!("Expected a whole number between {min} and {max}."))
}

fn update_wsl2_ini(existing: &str, updates: &[(&str, String)]) -> String {
    let mut lines: Vec<String> = Vec::new();
    let mut in_wsl2 = false;
    let mut seen_wsl2 = false;
    let mut written = vec![false; updates.len()];

    let flush_missing = |out: &mut Vec<String>, written: &mut [bool]| {
        for (idx, (k, v)) in updates.iter().enumerate() {
            if !written[idx] {
                out.push(format!("{k}={v}"));
                written[idx] = true;
            }
        }
    };

    for raw in existing.lines() {
        let trimmed = raw.trim();
        if trimmed.starts_with('[') && trimmed.ends_with(']') {
            if in_wsl2 {
                flush_missing(&mut lines, &mut written);
            }
            in_wsl2 = trimmed.eq_ignore_ascii_case("[wsl2]");
            if in_wsl2 {
                seen_wsl2 = true;
            }
            lines.push(raw.to_owned());
            continue;
        }
        if in_wsl2
            && !trimmed.starts_with('#')
            && !trimmed.starts_with(';')
            && let Some((key, _)) = trimmed.split_once('=')
        {
            let k = key.trim();
            if let Some(pos) = updates
                .iter()
                .position(|(uk, _)| uk.eq_ignore_ascii_case(k))
            {
                lines.push(format!("{}={}", updates[pos].0, updates[pos].1));
                written[pos] = true;
                continue;
            }
        }
        lines.push(raw.to_owned());
    }

    if in_wsl2 {
        flush_missing(&mut lines, &mut written);
    } else if !seen_wsl2 {
        if !lines.is_empty() && !lines.last().is_some_and(String::is_empty) {
            lines.push(String::new());
        }
        lines.push("[wsl2]".into());
        flush_missing(&mut lines, &mut written);
    }

    let mut out = lines.join("\r\n");
    if !out.is_empty() {
        out.push_str("\r\n");
    }
    out
}

fn write_atomic(path: &Path, content: &str) -> Result<()> {
    let parent = path.parent().ok_or("Invalid .wslconfig path")?;
    let tmp = parent.join(format!(".wslconfig.linuxcore-{}.tmp", std::process::id()));
    fs::write(&tmp, content.as_bytes())
        .map_err(|e| format!("Cannot write {}: {e}", tmp.display()))?;
    if let Err(e) = fs::rename(&tmp, path) {
        let _ = fs::remove_file(&tmp);
        return Err(format!("Cannot save {}: {e}", path.display()));
    }
    Ok(())
}

fn validate_swap_path(raw: &str) -> Result<String> {
    let p = Path::new(raw);
    if !p.is_absolute()
        || raw.chars().any(char::is_control)
        || p.extension()
            .and_then(|e| e.to_str())
            .is_none_or(|e| !e.eq_ignore_ascii_case("vhdx"))
    {
        return Err("Swap file path must be an absolute .vhdx path.".into());
    }
    Ok(raw.replace('\\', "\\\\"))
}

pub fn dispatch(args: &[&str]) -> Result<i32> {
    let path = wslconfig_path()?;
    match args {
        ["show"] => {
            if !path.is_file() {
                println!(
                    "No .wslconfig found at {}. WSL 2 uses Microsoft default allocations.",
                    path.display()
                );
            } else {
                let text = fs::read_to_string(&path)
                    .map_err(|e| format!("Cannot read {}: {e}", path.display()))?;
                println!("# {}\n{}", path.display(), text.trim_end());
            }
            Ok(0)
        }
        ["apply", preset @ ..] => {
            let mut updates: Vec<(&str, String)> = match preset {
                ["eco"] | ["eco", _] => vec![
                    ("memory", "512MB".into()),
                    ("processors", "2".into()),
                    ("swap", "1024MB".into()),
                    ("autoMemoryReclaim", "gradual".into()),
                ],
                ["balanced"] | ["balanced", _] => vec![
                    ("memory", "1024MB".into()),
                    ("processors", "4".into()),
                    ("swap", "2048MB".into()),
                    ("autoMemoryReclaim", "gradual".into()),
                ],
                ["custom", ram, cpus, swap, net] | ["custom", ram, cpus, swap, net, _] => {
                    let mem = bounded(ram, 256, 262144)?;
                    let cores = bounded(cpus, 1, 128)?;
                    let sw = bounded(swap, 0, 262144)?;
                    let mode = match *net {
                        "nat" | "mirrored" => (*net).to_owned(),
                        _ => return Err("Network mode must be nat or mirrored.".into()),
                    };
                    vec![
                        ("memory", format!("{mem}MB")),
                        ("processors", cores.to_string()),
                        ("swap", format!("{sw}MB")),
                        ("networkingMode", mode),
                        ("autoMemoryReclaim", "gradual".into()),
                    ]
                }
                _ => {
                    return Err(
                        "Usage: linuxcore profile show | apply eco [SWAP_VHDX] | apply balanced [SWAP_VHDX] | apply custom RAM_MIB CPUS SWAP_MIB nat|mirrored [SWAP_VHDX]".into(),
                    );
                }
            };
            let swap_arg = match preset {
                ["eco", s] | ["balanced", s] | ["custom", _, _, _, _, s] => Some(*s),
                _ => None,
            };
            if let Some(swap_path) = swap_arg {
                updates.push(("swapFile", validate_swap_path(swap_path)?));
            }
            let current = if path.is_file() {
                fs::read_to_string(&path)
                    .map_err(|e| format!("Cannot read {}: {e}", path.display()))?
            } else {
                String::new()
            };
            let next = update_wsl2_ini(&current, &updates);
            write_atomic(&path, &next)?;
            println!(
                "Updated {}.\nRun `linuxcore shutdown` (wsl --shutdown) when idle to apply new WSL 2 limits.",
                path.display()
            );
            Ok(0)
        }
        _ => Err(
            "Usage: linuxcore profile show | apply eco | apply balanced | apply custom RAM_MIB CPUS SWAP_MIB nat|mirrored"
                .into(),
        ),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn creates_and_preserves_wslconfig_sections() {
        let created = update_wsl2_ini(
            "",
            &[
                ("memory", "512MB".into()),
                ("processors", "2".into()),
                ("autoMemoryReclaim", "gradual".into()),
            ],
        );
        assert!(created.contains("[wsl2]\r\nmemory=512MB\r\nprocessors=2\r\n"));

        let existing = "# user note\r\n[wsl2]\r\nmemory=4GB\r\nnestedVirtualization=true\r\n\r\n[experimental]\r\nsparseVhd=true\r\n";
        let updated = update_wsl2_ini(
            existing,
            &[
                ("memory", "1024MB".into()),
                ("processors", "4".into()),
                ("autoMemoryReclaim", "gradual".into()),
            ],
        );
        assert!(updated.contains("# user note\r\n"));
        assert!(updated.contains("memory=1024MB\r\n"));
        assert!(updated.contains("nestedVirtualization=true\r\n"));
        assert!(updated.contains("processors=4\r\n"));
        assert!(updated.contains("autoMemoryReclaim=gradual\r\n"));
        assert!(updated.contains("[experimental]\r\nsparseVhd=true\r\n"));
        assert!(!updated.contains("memory=4GB"));
        assert_eq!(
            validate_swap_path("D:\\LinuxCoreX\\data\\swap.vhdx").unwrap(),
            "D:\\\\LinuxCoreX\\\\data\\\\swap.vhdx"
        );
        assert!(validate_swap_path("relative\\swap.vhdx").is_err());
    }
}
