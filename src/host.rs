//! The Windows adapter owns the WinForms message loop and the Kinect SDK.
//! Host the installed .NET Framework in this process on the STA thread.
use std::{
    ffi::{c_void, OsStr},
    os::windows::ffi::OsStrExt,
    ptr::null_mut,
};
type Ptr = *mut c_void;
type Wide = *const u16;
type Hr = i32;
#[repr(C)]
struct Guid(u32, u16, u16, [u8; 8]);
const CLSID: Guid = Guid(
    0x90f1a06e,
    0x7712,
    0x4762,
    [0x86, 0xb5, 0x7a, 0x5e, 0xba, 0x6b, 0xdb, 0x02],
);
const IID: Guid = Guid(
    0x90f1a06c,
    0x7712,
    0x4762,
    [0x86, 0xb5, 0x7a, 0x5e, 0xba, 0x6b, 0xdb, 0x02],
);
#[repr(C)]
struct ClrHost {
    unknown: [usize; 3],
    start: unsafe extern "system" fn(Ptr) -> Hr,
    other: [usize; 7],
    execute: unsafe extern "system" fn(Ptr, Wide, Wide, Wide, Wide, *mut u32) -> Hr,
}
#[link(name = "kernel32")]
extern "system" {
    fn LoadLibraryExW(path: Wide, file: Ptr, flags: u32) -> Ptr;
    fn GetProcAddress(module: Ptr, name: *const u8) -> Ptr;
}
type Bind = unsafe extern "system" fn(Wide, Wide, u32, &Guid, &Guid, *mut Ptr) -> Hr;
#[link(name = "ole32")]
extern "system" {
    fn CoInitializeEx(reserved: Ptr, model: u32) -> Hr;
}
#[link(name = "user32")]
extern "system" {
    fn MessageBoxW(window: Ptr, text: Wide, title: Wide, style: u32) -> i32;
}
fn wide(text: impl AsRef<OsStr>) -> Vec<u16> {
    text.as_ref().encode_wide().chain(Some(0)).collect()
}
pub fn show_error(msg: &str) {
    unsafe {
        MessageBoxW(
            null_mut(),
            wide(msg).as_ptr(),
            wide("DepthFocus Rust").as_ptr(),
            16,
        );
    }
}
fn check(hr: Hr, what: &str) -> Result<(), String> {
    if hr < 0 {
        Err(format!("{what} failed (0x{hr:08X}). Check the Kinect v2 runtime and .NET Framework installation."))
    } else {
        Ok(())
    }
}
pub fn run() -> Result<u32, String> {
    let executable = std::env::current_exe().map_err(|e| e.to_string())?;
    if !executable
        .file_name()
        .is_some_and(|s| s.eq_ignore_ascii_case(OsStr::new("DepthFocus.exe")))
    {
        return Err("Keep the executable named DepthFocus.exe.".into());
    }
    let file = executable.with_file_name("DepthFocus.Windows.dll");
    if !file.is_file() {
        return Err("Keep DepthFocus.Windows.dll beside DepthFocus.exe.".into());
    }
    let mut host = null_mut();
    let mut result = 1;
    // COM and CLR remain initialized for the entire process. The runtime
    // owns the interface until the Windows session and all callbacks end.
    unsafe {
        check(CoInitializeEx(null_mut(), 2), "Windows STA")?;
        let library = LoadLibraryExW(wide("mscoree.dll").as_ptr(), null_mut(), 0x800);
        if library.is_null() {
            return Err("Missing .NET Framework.".into());
        }
        let proc = GetProcAddress(library, b"CorBindToRuntimeEx\0".as_ptr());
        if proc.is_null() {
            return Err("Missing .NET runtime binding.".into());
        }
        let bind: Bind = std::mem::transmute(proc);
        check(
            bind(
                wide("v4.0.30319").as_ptr(),
                wide("wks").as_ptr(),
                0,
                &CLSID,
                &IID,
                &mut host,
            ),
            "CLR binding",
        )?;
        if host.is_null() {
            return Err("Missing CLR runtime host".into());
        }
        let v = &**(host as *const *const ClrHost);
        check((v.start)(host), "CLR startup")?;
        check(
            (v.execute)(
                host,
                wide(file).as_ptr(),
                wide("WindowsAdapter").as_ptr(),
                wide("Run").as_ptr(),
                wide("").as_ptr(),
                &mut result,
            ),
            "Windows adapter",
        )?;
    }
    Ok(result)
}
