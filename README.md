# Doomfist 0.1.16 · DLL source review

This snapshot contains the C# files used by the plugin and a build script. The game, plugin dependencies, icon, sounds, models, animation clips and E729.dat are excluded. This source tree can build and test the DLL without the asset archive. The plugin requires compatible assets to run. See src/Assets.cs for its runtime data reader. src/WaveVoice.cs uses Windows winmm.dll for skill audio.

## Verify the DLL

Install Python 3, the .NET SDK and the dependencies listed in manifest.json locally. Set ROR2_MANAGED to the game's Risk of Rain 2_Data/Managed directory and BEPINEX to the profile's BepInEx directory containing core and plugins. DOTNET can select a specific dotnet executable. Set CSC to the path of the Roslyn csc.dll used for the reference build (SDK 8.0.202). Run from this directory.

```
python tools/build.py test
```

The script compiles build/Doomfist.dll, runs the numerical tests and compares the file with SHA256SUMS. Compare that digest independently with the DLL inside the mod archive. Different compiler or dependency versions may change the result. Matching bytes establish the relationship between this source build and that DLL. They do not establish the safety of the code or the origin of assets.

## Source scope

The five C# files in build/players are adapted effect players from the project handoff. They are compiled along with src. They contain the rendering logic. Review their redistribution terms before publication. No open-source license has been selected for this local review copy.

## 中文说明

将 ROR2_MANAGED 指向游戏的 Managed 目录，将 BEPINEX 指向模组配置下的 BepInEx 目录。依赖版本见 manifest.json。运行上面的命令可以在没有素材的情况下重编译、执行数值测试并校验 DLL。运行角色仍需要配套素材。请核对 build/players 中五个特效脚本的再发布权限及项目许可证。此文件夹用于本地审阅。
