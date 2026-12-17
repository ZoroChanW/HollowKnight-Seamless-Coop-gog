# Scoped Windows repacker

[Upstream unity-scene-repacker 2.4.0](https://github.com/jakobhellermann/unity-scene-repacker/tree/b2479036de2678f32baa2cb1faa259cd10829884) by Jakob Hellermann · [MIT](../../docs/licenses/unity-scene-repacker.txt)

The Windows x64 binding uses a scoped worker pool for each synchronous export. Worker threads finish before returning to Mono. The caller retains the original interface and output ownership.

Use a fresh dependency checkout, Rust with the MSVC target and an x64 Visual Studio developer shell. From this repository's root run the following PowerShell commands.

```powershell
$patch = (Resolve-Path 'tooling/repacker/2.4.0-scoped-export.patch').Path
git clone https://github.com/jakobhellermann/unity-scene-repacker ../repacker-build
git -C ../repacker-build checkout --detach b2479036de2678f32baa2cb1faa259cd10829884
git -C ../repacker-build apply --check $patch
git -C ../repacker-build apply $patch
$env:RUSTFLAGS = '-C link-arg=/Brepro'
cargo build --manifest-path ../repacker-build/Cargo.toml --locked --release -p bindings
```

The Windows output is `../repacker-build/target/release/unityscenerepacker.dll`. Compiler and path differences may change its hash. Public Beta Setup verifies the official payload.
