# Doomfist · 末日铁拳

**模组作者 / Mod author** · [czauw](https://github.com/czauw)

A community survivor mod for Risk of Rain 2 on Windows. This release supports English and Simplified Chinese.

**[Download Doomfist v1.0](https://github.com/czauw/ROR2-Doomfist/releases/download/v1.0/Doomfist-release-v1.0.zip)** · [Dependencies](./manifest.json) · [SHA-256 checksums](./SHA256SUMS)

## 安装与操作

1. 在 r2modman 的《雨中冒险 2》配置中安装 [manifest.json](./manifest.json) 列出的依赖。
2. 下载上方的安装包，在 r2modman 设置中选择本地模组导入。手动安装时，将包内的 `plugins/Doomfist` 文件夹复制到 `BepInEx/plugins/`，保持 DLL 与 E729.dat 在同一目录。
3. 只启用一个版本。联机时请所有玩家使用同一版本。

| 按键 | 技能 | 操作 |
| --- | --- | --- |
| 左键 | 手炮 | 按住连射，停火后自动装弹 |
| 右键 | 火箭重拳 | 按住蓄力，松开出拳 |
| Shift | 裂地重拳 | 空中可减速或侧移，落地时朝镜头前方释放冲击波 |
| R | 毁天灭地 | 移动选点，按住右键拔高视角，左键或再次按 R 确认 |

技能音效使用 Windows 默认输出设备，受游戏主音量和音效音量控制。可在 `BepInEx/config/local.e729.doomfist.cfg` 的 `[Audio]` 中调节 `Volume`，默认值为 0.65。

## Installation and controls

Install the dependencies in [manifest.json](./manifest.json) in your Risk of Rain 2 profile. Import the linked ZIP as a local mod in r2modman, or copy its `plugins/Doomfist` folder into `BepInEx/plugins/`. Keep Doomfist.dll and E729.dat together. Enable one version and use the same build on all clients.

Hold primary to fire Hand Cannon. Hold secondary to charge Rocket Punch and release to dash. Use Shift for Seismic Slam. Press R for Meteor Strike, move to aim, hold secondary to raise the view and confirm with primary or R.

## Verify the build / 验证构建

The `v1.0` tag records the source used for the DLL. The `release` branch also includes the installable ZIP. To verify the DLL, install Python 3 and the .NET SDK, then set these environment variables.

| Variable | Path |
| --- | --- |
| `ROR2_MANAGED` | Game's `Risk of Rain 2_Data/Managed` folder |
| `BEPINEX` | Profile's `BepInEx` folder containing `core` and `plugins` |
| `DOTNET` | Optional path to the dotnet executable |
| `CSC` | Roslyn csc.dll used for the reference build, from SDK 8.0.202 |

从仓库根目录运行以下命令。第一条命令编译插件、执行数值测试并核对 DLL 哈希。其余命令在带有 sha256sum 和 unzip 的终端中验证下载包和包内 DLL。编译器及依赖版本可能影响结果。编译 DLL 无需原始素材，进入游戏需安装配套数据包。

```sh
python3 tools/build.py test
sha256sum -c SHA256SUMS
unzip -p Doomfist-release-v1.0.zip plugins/Doomfist/Doomfist.dll | sha256sum
```

Compare the last hash with the first line of SHA256SUMS. Compiler and game assembly versions can affect the result. A matching digest verifies the binary corresponds to the build. Review the code independently for safety.

## License / 许可

Original plugin code, build scripts and numerical tests are available under [MPL-2.0](./LICENSE). See [asset terms](./ASSETS_LICENSE.md) and [third-party notices](./THIRD_PARTY_NOTICES.md).

原创插件代码、构建脚本和数值测试采用 MPL-2.0。素材与第三方代码的适用范围见上述声明。

[Source code / 对应源码](https://github.com/czauw/ROR2-Doomfist/tree/v1.0)
