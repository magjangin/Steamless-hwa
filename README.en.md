[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> This is a translation of the Korean README. Linked documents are written in Korean.

# Steamless-hwa

Steamless is a SteamStub DRM unpacking tool developed by atom0s. This repository (`Steamless-hwa`) is a fork maintained by **화영왕 (Hwa-young-wang)**.

Steamless unpacks SteamStub DRM from compiled executables (PE32/PE64), making reverse engineering and modding go smoothly.

---

## 🚀 Key Features

- **SteamStub DRM removal**: Supports SteamStub versions 1.x, 2.x and 3.x, and targets both x86 and x64 architectures.
- **Both GUI and CLI supported**:
  - A user-friendly WPF-based graphical interface (`Steamless`)
  - A command-line interface optimized for automation scripts (`Steamless.CLI`)
- **Extensible plugin architecture**: Using the Steamless API, you can easily add custom unpacking modules and new unpacker variants.

---

## 🛠️ Project Structure

- **Steamless**: The main WPF-based desktop program.
- **Steamless.CLI**: The command-line (CLI) unpacking tool.
- **Steamless.API**: The core API library for developing custom plugins.
- **Steamless.Unpacker.Variant***: The built-in implementations of the SteamStub unpacking algorithms.
- **Steamless.Tests**: The unit test project that verifies the core API (AES decryption, pattern scanning, PE parsing, SteamStub encryption, option model).
- **ExamplePlugin**: An example plugin project that uses the Steamless API.

---

## 💻 Requirements

- **.NET Framework 4.8** or later
- Windows OS (to run the GUI)

---

## ⚙️ Building and Packaging

### Quick build script (recommended)
In PowerShell, `build.ps1` automatically locates Visual Studio's `MSBuild.exe` and runs a parallel build, tests and release bundle staging in one go:

```powershell
.\build.ps1 -Configuration Release -Test                 # Incremental build + staging to build\Release\ + unit tests
.\build.ps1 -Configuration Release -Clean -Test          # Clean bin/obj/build, then a clean build + unit tests
.\build.ps1 -Configuration Release -Clean -Test -Package # Clean build + tests + create the release ZIP archive
```

- Runnable output path: `build\Release\` (`Steamless.exe`, `Steamless.CLI.exe`, `Plugins\*.dll`)
- Release archive: `build\Steamless-hwa-v<version>.zip`

### Manual build in Visual Studio
1. Open the `Steamless.sln` solution file in **Visual Studio 2022** or later.
2. Set the build configuration to `Release` and build the solution.

---

## 📜 Usage

### GUI (Steamless)
1. Run `Steamless.exe`.
2. Browse to and open, or drag and drop, the target executable protected with SteamStub DRM.
3. Configure the unpacking options (keep section headers, import binding, etc.).
4. Click the **Unpack File** button. The unpacked executable is saved in the same location as the original file, with `.unpacked` appended.

### CLI (Steamless.CLI)
Run it from the Command Prompt (CMD) or a terminal:
```cmd
Steamless.CLI.exe [options] <executable_path>
Steamless.CLI.exe --file <executable_path> [options]
```

Main options:
- `--quiet`: Disable debug log output
- `--keepbind`: Keep the `.bind` section in the unpacked file
- `--keepstub`: Keep the DOS stub in the unpacked file
- `--dumppayload`: Dump the stub payload to disk
- `--dumpdrmp`: Dump `SteamDRMP.dll` to disk
- `--realign`: Realign the sections of the unpacked file
- `--recalcchecksum`: Recalculate the PE checksum of the unpacked file
- `--exp`: Use experimental features
- `--file <path>`: Explicitly specify the input file path
- `-v`, `--version`: Print the Steamless CLI version
- `-h`, `--help`: Print help

---

## 📋 Changelog

For detailed improvements and fixes, see [CHANGELOG.md](CHANGELOG.md).

---

## 🤝 Credits and Acknowledgements

- **atom0s**: The original developer of Steamless.
- Thanks to all the reverse engineering researchers and contributors who analyzed the SteamStub DRM variants and worked out how to bypass them.
