# 斥罪屏障：原资源恢复版（Godot 4.5）

游戏使用三个 AnimatedSprite2D 场景。早先的通用 Godot 粒子/Shader 草稿已替换为 Unity 原生播放后捕获的图集。
打开 BarrierPreview.tscn 按 F6，可并排查看普通屏障，并测试展开、受击、破碎和强化档。

| 皮肤 | 游戏使用场景 | 工程皮肤编号 |
| --- | --- | --- |
| 默认 | BarrierDefault2D.tscn | 0 |
| 偶尔醉陶 | BarrierSnow2D.tscn | 1 |
| 记叙 | BarrierEpoque2D.tscn | 2 |

## 恢复范围

- 直接加载原包的层级、网格、AnimatorController、AnimationClip、ParticleSystem 和 ParticleSystemRenderer。粒子发射形状、曲线、颜色渐变、生命周期、子发射器和自定义顶点流由 Unity 原生系统运行。
- 从原 GLES 编译程序中提取所需的 10 个 Shader，转换 GLSL/HLSL 语法、顶点语义与内建矩阵引用后重新编译。保留原采样、通道选择、双溶解、Ramp、扰动、自定义粒子流分支及 Blend/ZTest/ZWrite/Cull 状态。
- 恢复 71 个材质的参数和关键字；61 张贴图保留原 Clamp/Repeat、过滤、MipMap 和色彩空间设置。
- UV 滚动/旋转脚本按原序列化字段重建，原 Animator 可以继续驱动对应字段；这部分并非取得了鹰角的原 C# 源码。
- 记叙的 OnPlayEmitter 引用的第二个外壳预制体一并播放。
- 原 Animator 的 level=0 隐藏、level=1 普通、level=2 强化均已检查。游戏默认使用普通档，不再始终显示强化外观。

普通和强化循环均为 112 帧，展开 45 帧、受击 30 帧、破碎 45 帧，30 FPS。循环末尾有 8 帧交叉过渡，用于连接原生随机粒子的录制片段。

## 透明与辉光

图集不是普通直通 Alpha PNG。原 Shader 包含加法混合与独立 Alpha 混合；捕获时用黑/白背景各渲染一次，分离 RGB 发光项与背景透过率，保存为预乘 RGB/衰减 Alpha。

必须保留场景上的 barrier_premultiplied.gdshader，并让图集 process/fix_alpha_border=false、process/premult_alpha=false。否则零 Alpha 像素里的星光会被清除，或再次乘 Alpha 而变暗。普通图片查看器不能正确展示图集里的加法辉光。

Godot Mobile/Vulkan 抽查帧与对应预乘合成计算的平均误差约 0.046/255，99% 像素误差低于 0.48/255。

## 使用和游戏接入

场景原点是角色脚底，所有动画共用固定裁切锚点。默认自动显示；等获得屏障再显示可关闭 start_visible。

```csharp
var scene = GD.Load<PackedScene>("res://PenanceMod/effects/barriers/BarrierDefault2D.tscn");
var shield = scene.Instantiate<Node2D>();
AddChild(shield);
shield.Call("play_start"); // 完成后循环
shield.Call("play_hit");   // 完成后循环
shield.Call("play_break"); // 完成后隐藏
shield.Call("set_level", 1); // 可选：强化循环；0 为普通循环
```

游戏通过 BarrierVfxPatch 和 BarrierVfxController 自动观察真实 BarrierPower 状态。斥罪绑定当前模型的皮肤，无法从模型路径识别时使用该玩家的联网皮肤状态；其他角色统一使用默认。特效按角色 Bounds 居中/缩放，归零或移除时破碎，死亡和离场时清理。伤害预览不触发受击效果。

捕获采用固定相机，图集作为完整 2D 叠加层使用。与原游戏相机、前后遮挡和后处理仍可能存在差别，不宣称原游戏逐像素一致。

## 复现与验证

需要 UnityPy、lz4inv、requests、Pillow、NumPy 和已激活的 Unity/团结编辑器。本次使用团结 2022.3.61t5、OpenGL ES 后端捕获，Godot 4.5.1 Mobile/Vulkan 验证。

1. tools/convert_penance_shields.py --cache <原缓存>：提取原始材质数据和贴图到 tools/barrier_source；这些制作素材不打入游戏包。
2. tools/prepare_unity_barrier_restore.py --cache <原缓存>：标准化资源包压缩，生成与原字段匹配的捕获工程。
3. tools/restore_barrier_shaders.py --cache <原缓存>：提取原 GPU 程序，重编译 Shader，恢复材质和纹理设置。
4. 启动编辑器，参数：-batchmode -force-gles30 -projectPath build/barrier_unity_restore -executeMethod OriginalBarrierBaker.Capture。
5. tools/package_restored_barriers.py：打包原生帧为预乘图集和 SpriteFrames。
6. Godot 导入后运行 tools/configure_barrier_imports.py，再重新导入一次。
7. tools/test_barrier_integration.py：用事件替身在 Godot/.NET 中运行生产控制器，检查皮肤和生命周期；另做 Stable/Beta 编译与导出 PCK 验证。

baked/validation.json 记录帧数、可见帧、需要保留的零 Alpha 发光像素数量。
游戏使用带 2D 后缀的恢复版；早期实时草稿及其导出工具已清理。build 下的捕获工程和验证输出可以按上述步骤重新生成。

## 来源

[PRTS 资源站](https://torappu.prts.wiki/)，版本 26-10-29-15-36-11-33649006（366）。
原 battle/prefabs/effects/judge.ab SHA256：
5473e3b10973363e8a2c4e55a0f99c9bd2a874fb9720e0672e2c56b156233661。
原始资源权利归原权利人。
