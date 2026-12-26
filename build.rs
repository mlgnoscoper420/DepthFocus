fn main() {
    let env = std::env::var("CARGO_CFG_TARGET_ENV").unwrap();
    let dir = std::env::var("CARGO_MANIFEST_DIR").unwrap();
    let prefix = if env == "msvc" { "/DEF:" } else { "" };
    println!("cargo:rustc-link-arg-bin=DepthFocus={prefix}{dir}/exports.def");
    println!("cargo:rerun-if-changed=exports.def");
}
