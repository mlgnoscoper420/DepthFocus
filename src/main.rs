#![windows_subsystem = "windows"]
#![allow(non_snake_case)]

mod engine;
#[cfg(not(test))]
mod host;

#[cfg(not(test))]
fn main() {
    match host::run() {
        Ok(code) => std::process::exit(code as i32),
        Err(message) => {
            if !std::env::args_os().any(|s| s == "--test") {
                host::show_error(&message);
            }
            eprintln!("{message}");
            std::process::exit(2);
        }
    }
}
mod detail;
mod search;
mod object;
