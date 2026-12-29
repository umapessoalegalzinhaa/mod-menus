# GorillaHandMenu

An English-language BepInEx plugin project for Gorilla Tag (Steam PCVR).

## No `libs/` folder is required in the repository

The source repository contains no game DLLs and no `libs/` directory. GitHub Actions downloads temporary compile-time references into `BuildDependencies/Libs/` during each run. That folder is ignored by Git and is not included in the source ZIP.

The workflow downloads:
- Unity 2022.3.62 managed reference assemblies from the BepInEx Unity libraries host.
- BepInEx 5.4.23.6 from the official BepInEx GitHub release.

The versions are explicit so the workflow does not silently switch to an arbitrary "latest" package. `UNITY_VERSION` is configurable at the top of `.github/workflows/build.yml`.

## Build with GitHub Actions

1. Create a GitHub repository and upload the contents of this folder.
2. Open the **Actions** tab.
3. Select **Build GorillaHandMenu**.
4. Click **Run workflow** (or push a commit to `main` / `master`).
5. Wait for all dependency checks and the build step to pass.
6. Download the `GorillaHandMenu-<commit>` artifact from the completed run.

The generated DLL is:

`bin/Release/netstandard2.1/GorillaHandMenu.dll`

## Compatibility and verification

- Loader target: BepInEx 5 / Unity Mono, not BepInEx 6 / IL2CPP.
- Target framework: `netstandard2.1`.
- The Unity reference package is pinned to Unity `2022.3.62` as a compile-time API baseline. The current Gorilla Tag patch version was not detected from the user's own installation, so this is not a guarantee that every runtime API is identical.
- Gorilla Tag-owned classes are resolved through reflection to reduce compile-time coupling to `Assembly-CSharp`.
- Successful CI compilation means the source compiled against the downloaded reference assemblies. It does not prove that every gameplay feature works in the current game build. Check `BepInEx/LogOutput.log` and test only in a private room.

If the workflow fails while downloading Unity references, check whether the Unity version archive exists at `https://unity.bepinex.dev/libraries/2022.3.62.zip`. If the game has moved to another Unity patch, update `UNITY_VERSION` to the matching version available from that host.

## Included menu features

- Left-hand menu shown while the right controller's A button is held.
- Right index trigger pointer selection.
- Fly, Platforms, Speed Boost, Long Arms, No Clip, and Player ESP toggles.
- Gameplay effects are gated to private rooms by the current source.
- No feature intended to disrupt other players is included.

## Community references and security

Build structure was informed by community Gorilla Tag mod templates and build-tool examples. This project does not bundle third-party mod DLLs or copy third-party implementation files.

Sources:
- Gorilla Tag Mod Template: https://github.com/graicc/gorillatagmodtemplate
- Gorilla Tag Build Tools overview: https://github.com/Gorilla-Tag-Modding-Group/gorilla-tag-build-tools
- BepInEx official releases: https://github.com/BepInEx/BepInEx/releases
- BepInEx Unity reference libraries: https://unity.bepinex.dev/

The build workflow downloads only from the official BepInEx GitHub release and the BepInEx Unity libraries host. Review downloaded dependencies and source changes before using any plugin. No public repository can be guaranteed virus-free solely by its visibility.

## Project structure

```text
GorillaHandMenu/
├── .github/
│   └── workflows/
│       └── build.yml
├── Core/
│   ├── GameBridge.cs
│   ├── HandMenuController.cs
│   └── MenuButton.cs
├── Mods/
├── GorillaHandMenu.csproj
├── Plugin.cs
├── LICENSE.txt
└── README.md
```
