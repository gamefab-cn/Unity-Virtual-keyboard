# Unity 中英文虚拟键盘

用于 Unity 应用内输入的 uGUI 预制体，支持中文拼音和英文的全键盘、九宫格，以及数字和符号键盘。词库和字体随项目打包，补全和联想可离线使用。

![演示场景中的中文全键盘预览](docs/keyboard-preview.png)

## 运行演示

1. 用 Unity **2022.3.62f3** 打开项目。
2. 在 Project 面板中打开 [VirtualKeyboardDemo.unity](Assets/VirtualKeyboard/VirtualKeyboardDemo.unity)，点击 **Play**。
3. 点击键盘按键输入，在候选栏点选结果，将其写入上方的便笺输入框。

## 键盘操作

| 操作 | 用法 |
| --- | --- |
| 切换语言 | 在字母键盘顶部点击「中 / EN」或「EN / 中」。 |
| 切换布局 | 点击顶部「全键盘」或「九宫格」。语言保持为当前选择。 |
| 输入数字和符号 | 点击顶部「数字」或底部「123」进入数字页。数字页和符号页可用顶部按钮互相切换，也可直接点「全键盘」或「九宫格」回到之前的语言。 |
| 中文拼音 | 全键盘输入 `niha`，或在九宫格输入 `64426`，再点「你好」上屏。上屏后可继续点选「世界」等联想。 |
| 英文全键盘 | 字母会直接写入输入框。输入 `hel` 后可选 `hello` 补全，再选 `world`。完成单词后按空格也可触发联想。 |
| 英文九宫格 | 输入 `4355`，在候选栏选 `hello`，再选 `world`。 |
| 查看更多候选 | 组合串或「联想」右侧出现 `›` 时，点击该区域翻页。 |
| 空格和退格 | 有待上屏的拼音或九宫格组合时，空格提交当前默认候选，退格删除一个组合字符。组合为空时，空格和退格直接编辑输入框。 |
| 换行和完成 | 「换行」在允许换行的多行框中插入换行，其他情况下触发提交事件。「完成」提交输入并触发同一个事件。 |

## 接入自己的场景

1. 确认场景中有带 `GraphicRaycaster` 的 **Canvas**、一个 **EventSystem**，以及要接收输入的 **TMP_InputField**。当前项目使用旧版 Input Manager，演示场景配有 `StandaloneInputModule`。
2. 把 [VirtualKeyboard.prefab](Assets/VirtualKeyboard/VirtualKeyboard.prefab) 拖到 Canvas 下。预制体默认底部居中，参考尺寸为 **390 × 348**，可通过父 Canvas 的缩放适配界面。
3. 选中键盘，在 `VirtualKeyboard` 组件的 **Target** 字段拖入输入框。运行时切换输入框可调用 `keyboard.Bind(inputField)`。调用 `keyboard.Bind(null)` 可以解除绑定。
4. 如果要处理「完成」或单行框提交，在 Inspector 的 **Submitted** 事件中绑定处理函数，或用 C# 订阅：

```csharp
keyboard.Bind(inputField);
keyboard.Submitted.AddListener(HandleSubmitted);
```

`keyboard` 的类型为 `BilingualKeyboard.VirtualKeyboard`，`HandleSubmitted` 接收一个 `string`，值为输入框当前内容。监听方停用时调用 `keyboard.Submitted.RemoveListener(HandleSubmitted)`。普通输入变更可通过输入框的 `onValueChanged` 监听。

## 词库和联想

- [KeyboardLexicon.txt](Assets/VirtualKeyboard/KeyboardLexicon.txt) 保存项目自带词条和常用下一词联想。中文行使用「无声调拼音、Tab、空格分隔的候选词」格式。英文行用空格分隔单词。联想行使用「`zh-next` 或 `en-next`、Tab、前文、Tab、空格分隔的候选词」格式。
- [ChineseBase.txt](Assets/VirtualKeyboard/Resources/VirtualKeyboard/ChineseBase.txt) 包含 105,086 条中文拼音与词条对应记录，提取自 CC-CEDICT，授权为 CC BY-SA 4.0。
- [EnglishBase.txt](Assets/VirtualKeyboard/Resources/VirtualKeyboard/EnglishBase.txt) 包含 114,236 个补充英文词条，提取自 CMUdict。许可见 [CMUdict-LICENSE.txt](Assets/VirtualKeyboard/CMUdict-LICENSE.txt)。
- 当前中文单字读音和简体中文字体的授权见 [PinyinData-LICENSE.txt](Assets/VirtualKeyboard/PinyinData-LICENSE.txt) 和 [NotoSans-LICENSE.txt](Assets/VirtualKeyboard/NotoSans-LICENSE.txt)。

项目自带词库通过 Inspector 的 **Lexicon** 字段绑定。两份补充词库按资源路径自动加载。修改词库时保留 UTF-8 编码，重新进入 Play 模式即可加载新内容。

## 通过 Unity Package Manager 安装

本项目也可作为 UPM Git 包安装。在 Unity 的 **Package Manager** 中选择 **Add package from git URL...**，输入：

```text
https://github.com/gamefab-cn/Unity-Virtual-keyboard.git?path=Assets/VirtualKeyboard#v1.0.0
```

也可以在项目的 `Packages/manifest.json` 中添加：

```json
"com.gamefab-cn.virtual-keyboard": "https://github.com/gamefab-cn/Unity-Virtual-keyboard.git?path=Assets/VirtualKeyboard#v1.0.0"
```

安装后，从 `Packages/Bilingual Virtual Keyboard/VirtualKeyboard.prefab` 将键盘拖入场景中的 Canvas，并按上文绑定 `TMP_InputField`。包要求 Unity 2022.3 或更高版本，并依赖 TextMesh Pro 和 uGUI。

## 发布新版本

1. 将 `Assets/VirtualKeyboard/package.json` 中的 `version` 更新为新的 SemVer 版本，例如 `1.0.1`。
2. 提交并推送更改后，为该提交创建并推送对应的版本标签，例如 `v1.0.1`。
3. GitHub Actions 会验证标签和包版本一致，并自动创建带生成说明的 GitHub Release。之后用户可在 Git URL 末尾使用 `#v1.0.1` 安装该版本。

