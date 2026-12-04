use crate::{Result, name, require_guest, run, strings};
use std::{fs, io, os::windows::ffi::OsStrExt, path::Path};

fn move_new(from: &Path, to: &Path) -> Result<()> {
    #[link(name = "kernel32")]
    unsafe extern "system" {
        fn MoveFileW(from: *const u16, to: *const u16) -> i32;
    }
    let wide = |p: &Path| {
        p.as_os_str()
            .encode_wide()
            .chain(Some(0))
            .collect::<Vec<_>>()
    };
    let source = wide(from);
    let target = wide(to);
    // MoveFileW on the same volume publishes a complete archive and refuses an existing target.
    if unsafe { MoveFileW(source.as_ptr(), target.as_ptr()) } == 0 {
        return Err(io::Error::last_os_error().to_string());
    }
    Ok(())
}

pub fn backup(wsl: &Path, distro: &str, path: &str) -> Result<i32> {
    require_guest(wsl, distro)?;
    let dst = std::path::absolute(path).map_err(|e| e.to_string())?;
    if dst.exists() {
        return Err("Choose a new archive filename.".into());
    }
    let parent = dst.parent().ok_or("Invalid archive path")?;
    with_archive(parent, |archive| {
        let code = run(wsl, &strings(&["--export", distro, archive]))?;
        if code == 0 {
            move_new(Path::new(archive), &dst)?;
        }
        Ok(code)
    })
}

fn with_archive(parent: &Path, action: impl FnOnce(&str) -> Result<i32>) -> Result<i32> {
    let temp = parent.join(format!(".linuxcore-export-{}", std::process::id()));
    fs::create_dir(&temp).map_err(|e| format!("Cannot create staging directory: {e}"))?;
    let archive = temp.join("backup.tar");
    let result = archive
        .to_str()
        .ok_or_else(|| "Invalid archive path".to_owned())
        .and_then(action);
    if archive.is_file() {
        fs::remove_file(archive).map_err(|e| e.to_string())?;
    }
    fs::remove_dir(temp).map_err(|e| e.to_string())?;
    result
}

pub fn restore(wsl: &Path, distro: &str, folder: &str, archive: &str) -> Result<i32> {
    name(distro)?;
    if !Path::new(archive).is_file() || Path::new(folder).exists() {
        return Err("Select an existing tar archive and a new installation directory.".into());
    }
    run(
        wsl,
        &strings(&["--import", distro, folder, archive, "--version", "2"]),
    )
}

pub fn clone_guest(wsl: &Path, source: &str, new: &str, folder: &str) -> Result<i32> {
    require_guest(wsl, source)?;
    name(new)?;
    let dest = std::path::absolute(folder).map_err(|e| e.to_string())?;
    if dest.exists() || source.eq_ignore_ascii_case(new) {
        return Err("Choose a new name and directory.".into());
    }
    with_archive(dest.parent().ok_or("Invalid clone directory")?, |archive| {
        let code = run(wsl, &strings(&["--export", source, archive]))?;
        if code != 0 {
            return Ok(code);
        }
        restore(wsl, new, folder, archive)
    })
}
