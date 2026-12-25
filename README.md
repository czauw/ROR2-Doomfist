# 末日铁拳 · Doomfist

《雨中冒险 2》非官方幸存者模组 · A fan-made survivor for Risk of Rain 2

Windows · 简体中文 / English · [czauw](https://github.com/czauw)

**[GitHub 下载 / Download v2.0](https://github.com/czauw/ROR2-Doomfist/releases/download/v2.0/czauw-Doomfist-2.0.0.zip)** · [更新日志 / Release notes](https://github.com/czauw/ROR2-Doomfist/releases/tag/v2.0) · [English guide](#english-guide)

## 末日铁拳，冲突的信徒

瞄准队伍最前面的那只甲壳虫。它身后的怪物会跟着一起飞出去。要是后面刚好有堵墙，那就更好了。

**最佳防守**让你越打越能扛。火箭重拳、裂地重拳和毁天灭地每击中一名敌人，就能获得相当于最大生命值 5% 的临时屏障，单次施放最多获得 40%。

### 技能与操作

| 默认按键 | 技能 | 用法 |
| --- | --- | --- |
| 鼠标左键 | 手炮 | 按住连射，停火后自动装填。 |
| 鼠标右键 | 火箭重拳 | 按住蓄力，松开冲刺。被击退的敌人撞墙时会再受一次伤害。 |
| Shift | 裂地重拳 | 跃起后砸向地面，击飞前方的敌人。滞空越久，伤害越高。 |

冲刺途中按 **Shift**，可以借着火箭重拳的速度跃过峡谷。起跳后松开 **W**，就能相对镜头侧移、后退或斜后退。转动镜头可以瞄准落地时的冲击波。

### 特殊技能二选一

在配装界面选择 **R** 键技能。

- **毁天灭地**　跃上高空，在 4 秒内移动选点。按住右键拉远视角，按左键或再次按 R 确认。落点 8 米内的敌人受到的伤害是外圈的两倍。下一次火箭重拳冲得更远，直接命中和撞墙伤害都提高 50%。
- **强力格挡**　举起拳套格挡最多 3 秒，正面减伤 90%，其他方向减伤 75%。再次按 R 或施放其他技能可提前结束格挡。能量随时间积累，挨打充得更快。充满后，火箭重拳和裂地重拳各获得一次超强化。试试先用裂地重拳削弱周围敌人的护甲，再朝空中的怪物出拳。

攻击速度和移动速度都能提高火箭重拳和毁天灭地的伤害。来杯摩卡？

### 安装

两种方式任选其一。升级前请停用旧版末日铁拳，联机时所有玩家请使用同一版本。

#### r2modman 安装（推荐）

1. 打开 [r2modman](https://thunderstore.io/c/riskofrain2/p/ebkr/r2modman/)，选择 **Risk of Rain 2**，新建或选择一个配置。
2. 在 **Online** 中搜索 **Doomfist**，选择 **czauw** 发布的模组，下载时选择一并安装全部依赖。
3. 在 **Installed** 中确认 Doomfist 已启用，点击 **Start modded** 启动游戏。

如果已从 GitHub 下载 ZIP，也可以先在同一配置中装好[所需依赖](https://github.com/czauw/ROR2-Doomfist/blob/v2.0/manifest.json)，再从 **Settings** 导入本地模组，直接选择 ZIP，无需解压。

#### 手动安装

1. 将 [BepInExPack](https://thunderstore.io/c/riskofrain2/p/bbepis/BepInExPack/) 压缩包内 `BepInExPack` 文件夹中的内容解压到游戏根目录。确认 `winhttp.dll` 与 `Risk of Rain 2.exe` 位于同一目录。
2. 按各自页面的说明安装 [RoR2BepInExPack](https://thunderstore.io/c/riskofrain2/p/RiskofThunder/RoR2BepInExPack/)、[HookGenPatcher](https://thunderstore.io/c/riskofrain2/p/RiskofThunder/HookGenPatcher/) 和四个 R2API 模块（[R2API_Core](https://thunderstore.io/c/riskofrain2/p/RiskofThunder/R2API_Core/)、[R2API_ContentManagement](https://thunderstore.io/c/riskofrain2/p/RiskofThunder/R2API_ContentManagement/)、[R2API_Prefab](https://thunderstore.io/c/riskofrain2/p/RiskofThunder/R2API_Prefab/)、[R2API_Language](https://thunderstore.io/c/riskofrain2/p/RiskofThunder/R2API_Language/)）。请一并安装各页面列出的其他依赖。同一依赖只需安装一次，版本见[依赖清单](https://github.com/czauw/ROR2-Doomfist/blob/v2.0/manifest.json)。
3. 在 Thunderstore 下载模组 ZIP，或使用页面顶部的 GitHub 安装包。将包内的 `plugins/Doomfist` 文件夹复制到游戏目录下的 `BepInEx/plugins/`。
4. 确认 `BepInEx/plugins/Doomfist/` 下同时有 `Doomfist.dll` 和 `E729.dat`，然后从 Steam 启动游戏。

<details>
<summary>调整技能音量</summary>

技能音效跟随游戏的主音量和音效音量。若只想调整末日铁拳的技能音量，可在 `BepInEx/config/local.e729.doomfist.cfg` 的 `[Audio]` 下修改 `Volume`。默认值为 `0.65`，可设为 `0` 到 `1`，设为 `0` 即可静音。

</details>

## English guide

### Doomfist, Disciple of Conflict

Aim for the first Beetle in line. The rest of the pack goes flying with it. With any luck, there's a wall behind them.

**The Best Defense** grants a temporary barrier worth 5% of your maximum health for each enemy hit by Rocket Punch, Seismic Slam or Meteor Strike, up to 40% per cast.

| Default input | Skill | How to use it |
| --- | --- | --- |
| Left click | Hand Cannon | Hold to fire. Stop firing to reload automatically. |
| Right click | Rocket Punch | Hold to charge and release to dash. Knock enemies into a wall for a second hit. |
| Shift | Seismic Slam | Leap and slam down to launch enemies in front of you. More airtime means more damage. |

Press **Shift** during Rocket Punch to carry your momentum across a gap. Release **W** to steer sideways, backward or diagonally backward relative to the camera. Turn the camera to aim the shockwave.

### Choose a Special

Pick one of two skills for **R** in your loadout.

- **Meteor Strike** gives you 4 seconds to choose where to land. Move to aim, hold right click to zoom out and confirm with left click or R. Enemies within 8 m take twice the damage of those in the outer ring. Your next Rocket Punch travels farther and deals 50% more damage on both hits.
- **Power Block** reduces incoming damage by 90% from the front and 75% from other directions for up to 3 seconds. Press R again or use another skill to stop blocking. Getting hit speeds up charging. Fill the meter to supercharge one use of each punch. Try stripping armor from a crowd with Seismic Slam, then aim Rocket Punch at a flying enemy.

Attack speed and movement speed both increase the damage of Rocket Punch and Meteor Strike. Care for a Mocha?

### Installation

Choose one method. Disable older copies of Doomfist before upgrading. In multiplayer, use the same version on every client.

#### Install with r2modman (recommended)

1. Open [r2modman](https://thunderstore.io/c/riskofrain2/p/ebkr/r2modman/), select **Risk of Rain 2** and create or select a profile.
2. In **Online**, search for **Doomfist** by **czauw**. Download the mod with all dependencies.
3. Check that Doomfist is enabled in **Installed**, then click **Start modded**.

If you already have the GitHub ZIP, install the [required dependencies](https://github.com/czauw/ROR2-Doomfist/blob/v2.0/manifest.json) in the same profile. In **Settings**, import the ZIP as a local mod without extracting it.

#### Manual installation

1. Extract the contents of the `BepInExPack` folder from [BepInExPack](https://thunderstore.io/c/riskofrain2/p/bbepis/BepInExPack/) into your game directory. Check that `winhttp.dll` is next to `Risk of Rain 2.exe`.
2. Follow the instructions for [RoR2BepInExPack](https://thunderstore.io/c/riskofrain2/p/RiskofThunder/RoR2BepInExPack/), [HookGenPatcher](https://thunderstore.io/c/riskofrain2/p/RiskofThunder/HookGenPatcher/) and the four R2API modules ([R2API_Core](https://thunderstore.io/c/riskofrain2/p/RiskofThunder/R2API_Core/), [R2API_ContentManagement](https://thunderstore.io/c/riskofrain2/p/RiskofThunder/R2API_ContentManagement/), [R2API_Prefab](https://thunderstore.io/c/riskofrain2/p/RiskofThunder/R2API_Prefab/) and [R2API_Language](https://thunderstore.io/c/riskofrain2/p/RiskofThunder/R2API_Language/)). Include any additional dependencies listed on those pages. Install each dependency only once. See the [dependency list](https://github.com/czauw/ROR2-Doomfist/blob/v2.0/manifest.json) for versions.
3. Download the mod ZIP from Thunderstore or use the GitHub package linked above. Copy the `plugins/Doomfist` folder from the ZIP into `BepInEx/plugins/` in your game directory.
4. Check that `BepInEx/plugins/Doomfist/` contains both `Doomfist.dll` and `E729.dat`, then launch the game from Steam.

<details>
<summary>Adjust skill volume</summary>

Skill sounds follow the game's master and SFX volume settings. To adjust Doomfist's skills separately, edit `Volume` under `[Audio]` in `BepInEx/config/local.e729.doomfist.cfg`. The range is `0` to `1`, with a default of `0.65`. Set it to `0` to mute these sounds.

</details>

## 源码与许可 / Source and license

[版本源码 / v2.0 source](https://github.com/czauw/ROR2-Doomfist/tree/v2.0) · [SHA-256](https://github.com/czauw/ROR2-Doomfist/releases/download/v2.0/SHA256SUMS) · [MPL-2.0](https://github.com/czauw/ROR2-Doomfist/blob/v2.0/LICENSE) · [素材声明 / Asset terms](https://github.com/czauw/ROR2-Doomfist/blob/v2.0/ASSETS_LICENSE.md) · [第三方声明 / Third-party notices](https://github.com/czauw/ROR2-Doomfist/blob/v2.0/THIRD_PARTY_NOTICES.md)

<details>
<summary>编译与校验 / Build and verify</summary>

在 v2.0 源码目录下使用 Python 3 和 .NET SDK 构建插件。先安装游戏和模组依赖，再设置以下环境变量。编译 DLL 无需原始素材，游戏运行时仍需安装包中的 `E729.dat`。

Use Python 3 and the .NET SDK from the v2.0 source directory. Install the game and mod dependencies, then set the variables below. Building the DLL requires no raw assets. Playing the mod requires the packaged `E729.dat`.

| 变量 / Variable | 路径 / Path |
| --- | --- |
| `ROR2_MANAGED` | 游戏目录下的 `Risk of Rain 2_Data/Managed` / Game's managed assemblies |
| `BEPINEX` | 含 `core`、`plugins` 的配置目录 / Profile's `BepInEx` folder containing `core` and `plugins` |
| `DOTNET` | 可选，`dotnet` 可执行文件 / Optional path to the `dotnet` executable |
| `CSC` | 可选，正式版使用 SDK 8.0.202 的 Roslyn `csc.dll` / Optional path to Roslyn's `csc.dll` from SDK 8.0.202 |

```sh
python3 tools/build.py test
sha256sum -c SHA256SUMS
unzip -p czauw-Doomfist-2.0.0.zip plugins/Doomfist/Doomfist.dll | sha256sum
```

构建脚本会运行测试并校验编译出的 DLL。第二条命令校验 DLL 和 ZIP。最后一条命令输出包内 DLL 的哈希，应与 `SHA256SUMS` 第一行一致。编译器和依赖版本会影响结果。

The build script runs the tests and verifies the compiled DLL. The second command checks the DLL and ZIP. Compare the final hash of the packaged DLL with the first line of `SHA256SUMS`. Compiler and dependency versions can affect the result.

</details>

原创插件代码、构建脚本和测试采用 MPL-2.0。素材与第三方代码的许可范围见上方声明。

Original plugin code, build scripts and tests are licensed under MPL-2.0. See the notices above for asset and third-party terms.
