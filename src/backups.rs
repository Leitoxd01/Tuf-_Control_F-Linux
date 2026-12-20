// SPDX-License-Identifier: GPL-3.0-only
use std::{
    fs::{self, DirBuilder, OpenOptions},
    io::{self, Read, Write},
    os::unix::fs::{DirBuilderExt, OpenOptionsExt, PermissionsExt},
    path::{Path, PathBuf},
    time::{SystemTime, UNIX_EPOCH},
};

fn invalid() -> io::Error {
    io::Error::other("Ruta o configuración inválida")
}

fn directory(path: &Path) -> io::Result<()> {
    match DirBuilder::new().mode(0o700).create(path) {
        Err(e) if e.kind() == io::ErrorKind::AlreadyExists => (),
        other => other?,
    }
    if !fs::symlink_metadata(path)?.is_dir() { return Err(invalid()); }
    fs::set_permissions(path, fs::Permissions::from_mode(0o700))
}

fn valid(name: &str) -> bool {
    name.len() == 34 && name.starts_with("settings-") && name.ends_with(".json")
        && name.as_bytes()[9..29].iter().all(u8::is_ascii_digit)
}

fn list(dir: &Path) -> io::Result<Vec<String>> {
    let mut entries = vec![];
    for item in fs::read_dir(dir)? {
        let entry = item?;
        let name = entry.file_name().to_string_lossy().into_owned();
        if valid(&name) && entry.file_type()?.is_file() { entries.push(name); }
    }
    entries.sort_unstable_by(|a,b| b.cmp(a));
    Ok(entries)
}

fn read(path: &Path) -> io::Result<String> {
    if !fs::symlink_metadata(path)?.is_file() { return Err(invalid()); }
    let mut data = String::new();
    fs::File::open(path)?.take(65537).read_to_string(&mut data)?;
    if data.len() > 65536 {
        return Err(invalid());
    }
    Ok(data)
}

fn backup(root: &Path, dir: &Path) -> io::Result<String> {
    let contents = read(&root.join("settings.json"))?;
    let stamp = SystemTime::now().duration_since(UNIX_EPOCH).map_err(|_|invalid())?.as_nanos();
    let name = format!("settings-{stamp:020}.json");
    let temp = dir.join(format!(".tmp-{stamp}"));
    let mut file = OpenOptions::new().create_new(true).write(true).mode(0o600).open(&temp)?;
    let result = (|| {
        file.write_all(contents.as_bytes())?;
        file.sync_all()?;
        fs::hard_link(&temp, dir.join(&name))
    })();
    fs::remove_file(temp)?;
    result?;
    for old in list(dir)?.iter().filter(|n| **n != name).skip(9) {
        fs::remove_file(dir.join(old))?;
    }
    Ok(name)
}

pub fn run(args: &[String]) -> io::Result<()> {
    let home = PathBuf::from(std::env::var_os("HOME").ok_or_else(invalid)?);
    if !home.is_absolute() { return Err(invalid()); }
    let root = home.join(".config/tuf-control-rust");
    let dir = root.join("backups");
    directory(&root)?;
    directory(&dir)?;
    match args {
        [op] if op == "--backup" => println!("{}", backup(&root, &dir)?),
        [op] if op == "--list" => for name in list(&dir)? { println!("{name}"); },
        [op, name] if op == "--read-backup" && valid(name) => print!("{}",read(&dir.join(name))?),
        _ => return Err(invalid()),
    }
    Ok(())
}

#[test]
fn names_are_local() {
    assert!(valid("settings-01234567890123456789.json"));
    for name in ["../settings.json", "/etc/passwd", "settings-0123456789012345678/.json"] {
        assert!(!valid(name));
    }
}
