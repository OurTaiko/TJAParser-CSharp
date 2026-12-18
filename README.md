# TJAParser-CSharp

（2026-12-11 由 `TJAParser` 改名；旧地址会重定向到这里。Rust 版在 [TJAParser-Rust](https://github.com/OurTaiko/TJAParser-Rust)。）

OurTaikoPlay 实际游玩所用的 TJA 解析器与谱面模型，独立成库，供三处共用：

- 游戏 OurTaikoPlay 与 OurTaikoView_Web 以 UPM 包引用（源码编译，不发 DLL）；
- 两站后端（Fanmade、OurTaikoDatabase）通过命令行工具 `tjaparser` 计算每个谱面块的**内容哈希**。

内容哈希回答「这还是不是同一份谱面」：对解析后的可游玩对象求 SHA-256，所以改标题、译名、MAKER、注释、星数都不会改变它，而任何影响游玩的改动都会。它和文件 SHA 并存：文件 SHA 继续用于对象存储寻址与下载校验。背景与决策见 `OurTaikoLogs/TJAParser/AGENTS.md`。

## 目录

```
package.json                 UPM 包清单（org.ourtaiko.tjaparser）
Runtime/                     纯 C# 源码，Unity 与 dotnet 共用；asmdef 禁止引用 UnityEngine
  TjaParser.cs TjaLines.cs TjaNumber.cs TjaTime.cs     解析
  TaikoChart.cs ChartSide.cs JudgeShift.cs NoteMoji.cs  谱面模型及解析时填充的派生数据
  SongInfo.cs                头部与块列表：Blocks 是文件里每个 #START，游戏与服务器用同一份；哪个座位玩哪块是游戏的事
  ChartCanonical.cs          谱面对象的规范文本
  ChartHash.cs               块哈希：ChartHash.Of(chart)、ChartHash.OfFile(text)
  LaneAlpha.cs               #LANE_ALPHA 的数据与求值
  NoteScroll.cs ScrollClockTimeline.cs  音符在轨道上的位置（普通／BM／HB 滚动、#SUDDEN、整像素），游戏、View_Web、CharTaiko 共用
  编辑器用（游戏不需要，见 Documentation~/Editor-API.md）：
  TextSpan.cs TjaDiagnostic.cs TjaMessages.cs           位置与行列、诊断及其中日文
  TjaAnalysis.cs ChartSourceMap.cs TjaDocument.cs        一块的分析、源码映射、文档版本
  TjaSyntax.cs TjaSchema.cs TjaLint.cs                   语法 token、指令与头部表、编辑器检查
  TjaCompletion.cs TjaHover.cs TjaSignatureHelp.cs TjaFolding.cs TjaSummary.cs
  TjaQuickFix.cs TjaFormat.cs TjaRefactor.cs             补全、悬停、参数提示、折叠、摘要；修复、格式化、重构
Documentation~/              TJA-Specification.md 语法规范；Editor-API.md 编辑器接口；IDE-Plan.md IDE 计划书；Parser-TODO.md 待办与记录
Editors~/vscode/             VS Code 客户端（语言服务的测试客户端）
dotnet~/                     Unity 忽略的目录：dotnet 工程
  OurTaiko.TjaParser/        netstandard2.1 类库，编译 ../../Runtime/**/*.cs
  tjaparser/                 net10 命令行工具
  OurTaiko.TjaParser.LanguageServer/  tja-language-server（LSP）
  OurTaiko.TjaParser.Tests/  xunit 测试与 fixture（golden 差分、fuzz、各功能）
  OurTaiko.TjaParser.Benchmarks/      BenchmarkDotNet 基准（解析与编辑器）
  Corpus/                    生成测试谱面（测试与基准共用）
  tools/diff-corpus.sh       两个版本对整个谱库的 inspect 差分
  OurTaiko.TjaParser.Reference/  写出语料和本库对每一块的读数（哈希、真打配点、音符文字、计分时长），供其他语言的实现对照
```

其他语言的实现各在自己的仓库，都以本库为准：Rust 版是 [TJAParser-Rust](https://github.com/OurTaiko/TJAParser-Rust)，它的 `compare.sh` 用上面的 Reference 工程逐块对照。改 `Runtime/` 里影响读数的东西后，要让那边跟着改并重跑对照。

`Runtime/` 下的文件就是游戏仓库 `Assets/OurTaiko/Runtime/Core` 里对应文件的唯一版本；游戏改为引用本包后不再各自保留副本。

## Unity 引用

`Packages/manifest.json`：

```json
"org.ourtaiko.tjaparser": "https://github.com/OurTaiko/TJAParser-CSharp.git#v0.25.0"
```

程序集 `OurTaiko.TjaParser` 自动引用（`autoReferenced`），命名空间仍是 `OurTaiko`，游戏代码不需要改 `using`。游戏锁定 tag；服务器端 CLI 用同一个 tag 构建，哈希口径才一致。

## 命令行

```bash
cd dotnet~ && dotnet build TJAParser.slnx && dotnet test TJAParser.slnx
```

```
tjaparser hash <file|->                       游戏能列出的块：course、side、level、branching 与哈希（JSON）
tjaparser inspect <file|->                    头部元数据 + 文件里每个 #START 块 + 已列出块的哈希与各路线音符（JSON），服务器登记谱面用
tjaparser canonical <file|-> [course] [side]  某一块被哈希的规范文本（排查两份谱面为何不同）
tjaparser version                             算法版本，如 v2
```

`inspect` 让两站不再自己解析 TJA。头部：`titles`／`subtitles` 两个字典，键 `origin` 是 `TITLE`／`SUBTITLE` 原样（副标题带 `--`），其余键是语言码 en/ja/ko/zh/zh_tw，值原样——服务器整份存、整份返回，客户端自己按语言挑；另有 `maker`、`genre`、`notesDesigners`、`bpm`、`offset`、`demoStart`、`wave`、`movie`、`movieOffset`、`scenePreset`（`SCENEPRESET` 原文去首尾空白，没有时是空串）、`lyrics`（`LYRICS`／`LYRICFILE` 的文件名数组，没有时是空数组）、`preImage`（`PREIMAGE` 原文，曲绘图片，没有时是空串）、`bgImage`（`BGIMAGE` 原文，演奏背景图片，没有时是空串）。`blocks`：文件顺序，每块 `line`、`course` 原文、`name` 归一后的难度名、`side`、`player`、`style`、`level`、`branching`、`hasNotes`、`maker`，以及 `hash` 或 `error`、`warnings`。能解析的块另有 `offset`（该块生效的 `OFFSET`，秒，取到 0.001 毫秒的格；`OFFSET` 可以在后面的 `COURSE` 里重写，所以按块给）和 `hashWithoutOffset`（把 `OFFSET` 当作 0 时该块的哈希，见下「不含 OFFSET 的哈希」），服务器用这两项认出只改了 `OFFSET` 的块：成绩保留，回放的输入时刻整体平移。能解析的块还有 `notes`：玩家在每条路线上要打的咚／咔（1–4，连打与气球不算）按时间排列，`{"<路线>":{"ms":[…],"kinds":[…]}}`，无分歧的块只有 `unbranched`，分歧块有 `normal`／`expert`／`master`（共通段加上每个分歧在该路线实际演奏的那条，缺 `#E` 用 `#N`、缺 `#M` 用 `#E`，与游戏 `ResolveRoute` 相同）。`ms` 是 `ChartNote.RawMs`：从 `#START` 起的毫秒数，含 `#DELAY`、不含 OFFSET、不取整（`Time` 是取整到毫秒的游玩时刻）。两站用它计算难度定数的原始值（`OurTaikoLogs/Fanmade/docs/2026-10-25-difficulty-constants.md`）；它不进规范文本，哈希不变。能解析的块还有 `scoring`：该块的真打分数表（`ShinuchiScoring`），`{"goodPoints":…,"okPoints":…,"longHitPoints":100,"kiwamiThreshold":…}`；一局的分数是（良 + Ad-Lib 良）× `goodPoints` +（可 + Ad-Lib 可）× `okPoints` + 连打与气球的总打数 × `longHitPoints`，服务器用它从判定数量算分和极分线。同样不进规范文本。

读文件时直接报错（`FormatException`，退出码 4）的情况，游戏与服务器一致：COURSE 不是 Easy/Normal/Hard/Oni/Edit（含 0–4、Ura）——先扫整个文件再解析；同一难度同一侧别写了两次；`#START` 后不是空、P1、P2。留给服务器按返回结果判断的：`level` 不在 1–10、`hasNotes` 为假、STYLE:Double 却无 player。`maker` 按 Database 规则：`NOTESDESIGNERn` 记该难度，否则 `MAKER`。

注释与换行：`//` 到行尾；`/* … */` 可跨行（OpenTaiko 不支持，本库扩展），行内的块注释留一个空格，未闭合则到文件末尾；两者都不能转义，所以 `TITLE:http://…` 和 OpenTaiko 一样截成 `http:`。CRLF、单独的 CR 与 LF 都算换行。

气球打数可以直接写在音符上：`7[10]008,`、`9[10]008,`（OpenTaiko 不支持，本库扩展）。方括号紧跟在 7 或 9 后面，里面只能是大于 0 的整数，可以有空格，不能跨行；写在别的音符上、写错数值或方括号没闭合都会报 `FormatException`。内联打数仍占 BALLOON／BALLOONNOR／BALLOONEXP／BALLOONMAS 列表的一个序号，只是不用那个值，所以给某个气球加上它不会让后面的气球错位。写在 `#N`／`#E`／`#M` 里的只属于该路线，写在共通段的三条路线都用它。哈希只看最终打数，`7[10]` 和 `BALLOON:10` 加 `7` 是同一份谱面。

音符字符：`0`–`9`，以及 OpenTaiko 的 `F`（Ad-Lib，隐藏的加分音符）和 `G`（Kadon，紫色音符，咚和咔各打一下）。`F` 同样只认大写、会结束未闭合的连打；它不画也没有音符文字（`NoteMoji.None`，-1），音符文字的连段计算跳过它，`NoteKind.AdLib` 的值为 15。`G` 只认大写，与 OpenTaiko 相同；它是普通音符，会结束未闭合的连打，音符文字是新加的第 12 帧 カドン（`NoteMoji.Kadon`，OpenTaiko 用的是 ドン(大)），`NoteKind.Kadon` 的值为 16。`C`（地雷，打中扣分的音符）只认大写，是普通音符、会结束未闭合的连打；它要画但没有音符文字（`NoteMoji.None`），在连段里占位置但不算咚，`NoteKind.Mine` 的值为 12。`E` 在 OpenTaiko 里标为未使用，照它对未知符号的处理：占一格、不产生音符、记警告，遇到未闭合的连打先在该处结束连打；小写 `e` 仍报错。`A`、`B`（OpenTaiko 的手拉手大咚、大咔）只认大写，读成 `BigDon`、`BigKa` 并置 `ChartNote.Partner`，判定、计分、音符文字与 `3`、`4` 相同；`Partner` 不进规范文本，所以哈希也与 `3`、`4` 相同。其余字母音符仍报 `NotSupportedException`。`inspect` 的 `notes` 仍只含 1–4，不含 `C`、`F` 和 `G`。

轨道背景透明度 `#LANE_ALPHA <target>[%] [ms]`（OpenTaiko 没有，本库扩展）：`target` 是 0–100 的百分比；`ms` 可省（默认 0，立即切换），向零取整到毫秒，正数从指令处起在这么长时间内线性过渡，负数从「指令处 + ms」过渡到指令处。结果在 `TaikoChart.LaneAlphas`（`ChartLaneAlpha`：`Time`、`StartTime`、`EndTime`、`Alpha` 0–1、`BranchId`／`Route`，按 `StartTime` 排序），`LaneAlpha.At(…)` 是求某时刻透明度的参考实现（初始不透明，最后开始的指令接管、从当时的值过渡）。缺参数、读不出、超出 0–100 或多了参数：丢弃并记警告。它只是外观，不进规范文本，哈希不变。

音符在轨道上的位置：`NoteScroll.Distance(note, time, clocks, travel)` 给出音符此刻离判定点的横纵距离（`travel` 是一小节在轨道上的长度，Nijiiro 版式为 `NoteScroll.MeasureWidth` 1440），`TailDistance` 是连打尾，`Appeared` 判断 `#SUDDEN` 的音符是否已出现；BM／HB 滚动按 `ScrollClockTimeline`（每条路线的拍子时钟）移动。游戏时钟按整毫秒读、位置向零取整到整像素，与 OpenTaiko 相同；音符自己的时刻在 0.001 毫秒的格上，不截到整毫秒（`TjaTime`）。2026-11-05 从 OurTaikoPlay 原样移入（游戏、View_Web 与 CharTaiko 原来各有一份相同的副本）；它只读 `TaikoChart`，不参与解析与哈希，别的格式读成 `TaikoChart` 后同样适用。

完整语法规范（含 `#LANE_ALPHA` 的游戏接入要求）见 [`Documentation~/TJA-Specification.md`](Documentation~/TJA-Specification.md)。

输入必须是 UTF-8（可带 BOM）；后端先做自己的 UTF-8 规范化再调用。退出码：0 完成（解析失败的块在 JSON 里带 `error`、无 `hash`），2 用法错误，3 读不到输入或不是 UTF-8，4 文件被拒绝（`hash`、`inspect`）或 `canonical` 指定的块不存在或解析失败。

```json
{"version":2,"prefix":"v2:","blocks":[
  {"course":"Oni","side":"single","level":10,"branching":false,"hash":"v2:848c…9a47"},
  {"course":"Edit","side":"p1","level":10,"branching":true,"error":"Long note is missing its 8 tail …"}]}
```

块的列表与顺序和 `SongInfo.Blocks` 一致：文件里每个 `#START`，按文件顺序；`COURSE:3`、`COURSE:Ura` 等写法归一为 `Oni`、`Edit`。同一难度同一侧别写了两次、或有不认识的 COURSE，整个文件被拒绝（退出码 4），不会只取其中一块。

发布到服务器：

```bash
cd dotnet~ && dotnet publish tjaparser -c Release -r linux-musl-x64 -o out   # 自包含单文件、裁剪，选项在 tjaparser.csproj 里
```

## 编辑器接口（`TjaParser.Analyze`）

完整说明与示例见 [`Documentation~/Editor-API.md`](Documentation~/Editor-API.md)，IDE 计划见 [`Documentation~/IDE-Plan.md`](Documentation~/IDE-Plan.md)。

给谱面 IDE 用，游戏与服务器仍用 `TjaParser.Parse`（不记录这些，行为与分配不变）。`TjaParser.Analyze(text, course, side)` 返回 `TjaAnalysis`：

| 成员 | 内容 |
|---|---|
| `Chart` | 解析出的谱面；遇到错误不停下，按各错误的恢复规则继续读（头部值读不出用默认、不认识的音符当空白、坏的 `#BPMCHANGE`/`#MEASURE` 丢弃……）。没有该块时为 null |
| `Diagnostics` | 每一处问题：`Code`（`TJA1001`–`TJA1017` 错误、`TJA2001`–`TJA2016` 警告（`TJA2005` 已不用），见 `Runtime/TjaDiagnostic.cs`）、`Message`（与 `Parse` 的异常、`Warnings` 同一文字）、`Args`、`Line`、`Span` |
| `SourceMap` | 音符、连打尾、小节线、各类事件在原文中的位置；`NoteAt(offset)` 反查 |
| `Measures`、`Played(route)` | 小节表（时刻、BPM、拍长、格数、所属路线），某路线实际经过的小节 |
| `StateAt(offset)` | 某位置生效的状态：时刻、BPM、SCROLL、拍长、GOGO、小节与格、分歧路线、开着的连打、下一个气球的打数 |
| `Lines` | 偏移与行列互换（行从 1、列从 0，UTF-16） |

位置都是 `TextSpan`：原文的 UTF-16 偏移（BOM 计入）。

编辑器里文本一直在变，用 `TjaDocument`：`new TjaDocument(text)`，每次修改用 `WithText(text, version)` 或 `WithChange(start, length, text, version)` 得到新快照，`Analyze(course, side)` 按需分析某一块，`Blocks` 列出每个 `#START`。改动没碰到的块（它的行与它之前的每个头部行都没变、只是整体挪动）不重读，而是把上一版的分析移到新位置，结果与重新分析完全相同。分析可在后台线程进行并用 `CancellationToken` 取消；快照之间互不影响，可多线程同时读。`Syntax`（`TjaSyntax.Tokenize`）把全文切成无损的语法 token（空白、换行、注释、头部键与值、指令与参数、各种音符、逗号……），拼起来就是原文，供高亮、折叠与格式化使用。

### 语言服务（LSP）

`dotnet~/OurTaiko.TjaParser.LanguageServer` 是 `tja-language-server`：标准输入输出上的 LSP 服务（增量同步，改动后在后台重读诊断、新改动取消旧的读取），VS Code 客户端在 `Editors~/vscode`（说明见其 README），Monaco 等其它编辑器以同样方式连接。提供：诊断（解析器的 TJA1xxx／2xxx 与编辑器检查 TJA3xxx）、补全、悬停、参数提示、折叠、语义着色（音符按种类）、Inlay hint（小节号、时刻、BPM）、Code lens（每块音符数、最大连击、时长、密度峰值、哈希），以及给预览用的自定义请求 `tja/timeAt`（光标处的时刻）与 `tja/noteAt`（某时刻最近的音符在源码中的位置）。这些功能都在库里（`TjaCompletion`、`TjaHover`、`TjaSignatureHelp`、`TjaFolding`、`TjaSummary`、`TjaLint`、`TjaSyntax`），不依赖 LSP，其它编辑器也可直接调用。诊断、悬停、补全说明、参数提示、快速修复与重构的标题、Code lens 有英文、中文、日文三种（服务按客户端 initialize 的 `locale`；库里是 `TjaDiagnostic.MessageIn`、`TjaKeyword.SummaryIn`、`TjaBlockSummary.TitleIn` 与各功能的 `language` 参数，`zh…`／`ja…` 之外为英文）。

## SongInfo 的结构

| 成员 | 内容 |
|---|---|
| `Titles`、`Subtitles` | `origin` + 语言码 → 原样文本 |
| `Language`、`Title`、`Subtitle` | `Read` 被要求的语言，以及据此挑出的显示文本（副标题去掉开头 `--`／`++`）；`DisplayTitle(lang)`／`DisplaySubtitle(lang)` 可按别的语言再挑 |
| `Genre`、`Maker`、`NotesDesigners`、`Bpm`、`Offset`、`DemoStart`、`Wave`、`Movie`、`MovieOffset`、`PreImage`、`BgImage` | 其余头部 |
| `Blocks` | 文件里每个 `#START`（`TjaBlock`：`Line`、`Course` 原文、`Difficulty`、`Side`、`Player`、`Style`、`Level`、`IsBranching`、`HasNotes`、`Maker`），文件顺序 |
| `Block(d, side)` | 某难度某侧别的那一块，没有则 null |

库里没有"座位"的概念。1P 读 p1 再 single、2P 读 p2、single、p1 这套选块规则在游戏仓库的 `SeatBlocks`（`PlayedBlock`、`Courses(seat)` 等扩展方法）里，服务器不需要它。

## 容错（照 OpenTaiko，均记入 `TaikoChart.Warnings`）

- 没有开着的连打时遇到 `8`：当空白。
- 连打开着时又来连打头 5／6／7／9：当空白（TaikoJiro 的 `9…9…8` 写法）。
- 连打开着时来了 1–4 普通音符：连打在该处结束，音符照常放入。
- 到 `#END` 连打还开着：在 `#END` 处结束。
- 连打状态按路线各存一份：共通段开的连打三条路线各自用自己的 `8` 收尾（收尾时刻不同则保留第一条，并警告）；路线里开的连打可以跨过 `#E`／`#M`／下一个分歧，直到该路线再出现 `8` 或 `#END`。
- 分歧没写 `#N`：普通路线为空。`#BRANCHSTART` 与第一个路线标记之间的音符算共通段，各路线从分歧起点重叠着写。
- 仍然报错（`FormatException`）：同一路线写两次、`#N`／`#E`／`#M` 或 `#BRANCHEND` 不在分歧里、小节在分歧边界前缺逗号、BPM／MEASURE 非法。

## 规范文本与哈希

`ChartCanonical.Write(chart)` 把 `TjaParser.Parse` 产出的 `TaikoChart` 写成固定顺序、固定写法的文本，`ChartHash.Of` 对其 UTF-8 字节求 SHA-256，前缀 `v2:`（`v2` 起时刻四舍五入到 0.001 毫秒，不再截到整毫秒；位置不再逐格累加；节拍时钟写到小数 12 位。同一张谱换格数写法，三种滚动方式下哈希都相同，见规范 5.2、5.3）。原则是**只写玩到的**：BPM、MEASURE、SCROLL 怎么写都不影响，只要每个物件的真实时间和在屏幕上的流动速度相同，哈希就相同。

写进去的：时长；每个音符与小节线的种类、时刻、结束时刻、运动方式（普通滚动写速度 = BPM × SCROLL 的横纵两个积；BM/HB 滚动写头尾的节拍时钟与有效 SCROLL）、SUDDEN 两个时刻、气球数、所属分歧与路线、是否显示、是否分歧首小节；分歧的条件、阈值、大音符限定、l 范围、LEVELHOLD、路线映射、各路线首个物件；SECTION、JPOSSCROLL、GOGO、LEVELHOLD；BPM 时间线只在谱面含 BM/HB 物件时写（同一时刻只留最后一点、BPM 不变的点去掉）；以及游戏实际遍历的 NoteLists（公共段与每条路线）。

不写的：TITLE、SUBTITLE 及译名、MAKER、GENRE、WAVE、DEMOSTART、COURSE 与 LEVEL（块由 course/side 作键，星数是元数据）；OFFSET（时刻已是相对音频的真实时间，OFFSET 不同则时刻不同）；写下的 BPM、拍位置 `Beat`、`Tempos`（它们驱动连击表情与节拍动画，不决定音符）；连打尾的 BPM（渲染不用）；解析警告；音符下的文字帧。

数字用最短往返十进制（`R`，InvariantCulture），负零写 `0`，无穷写 `inf`；速度乘积四舍五入到小数 9 位，所以 150 × 0.8 与 120 × 1 相同。枚举写整数值。

等价示例（测试 `HashTests`）：`BPM:120` ≡ `BPM:150` + 块首 `#BPMCHANGE 120` ≡ `BPM:240` + `#MEASURE 8/4` + `#SCROLL 0.5` ≡ `BPM:60` + `#MEASURE 2/4` + `#SCROLL 2`；小节中间无效的 `#BPMCHANGE` 也不影响。不等价：OFFSET 变、速度变（只改 SCROLL 或只改 BPM）、BM 滚动下改 MEASURE（节拍时钟间距变）。

**不含 OFFSET 的哈希**：`OFFSET` 把一块的全部时刻整体平移，别的都不变。`ChartHash.OfFile(text, info, withoutOffset: true)` 给每块多算一个 `HashWithoutOffset`（单块用 `ChartHash.WithoutOffset(text, block)`）：把 `OFFSET` 当作 0 再读一遍该块，对规范文本求同样的哈希，前缀相同。两份文件的同一块 `HashWithoutOffset` 相同而 `Hash` 不同，就是只相差 `OFFSET`（`Chart.Offset` 之差）；没有 `OFFSET` 或 `OFFSET:0` 的块两个哈希相等。要重读一遍而不是把时刻减回去，是因为时刻是减去 `OFFSET` 之后才取到格上的：恰在半格的时刻（如 BPM 128 的十六分音符）取整方向会随 `OFFSET` 变。测试 `HashWithoutOffsetTests`。

**版本规则**：`Runtime/` 里任何会改变 `TaikoChart` 内容或规范文本的改动，都要把 `ChartCanonical.Version` 加一，重新钉住 `KnownVectorTests` 的向量，并让两站对全部谱面重算；只改标题处理、警告文字或性能的改动不升版本。`package.json` 的版本与 git tag 随每次发布更新。

## 真打计分（0.17.0）

`ShinuchiScoring.Of(chart)` 给出一张谱面的真打分数表：良分 `GoodPoints`（初值）、可分 `OkPoints`、黄条与气球每打 `LongHitPoints`（100），以及极分线 `KiwamiThreshold`。它只由谱面决定（难度、音符、气球打数、黄条与气球的时长），游戏、网站、编辑器读到的是同一组数字。调用时从音符算出，不进 `ChartCanonical`，不影响哈希。

```text
c = 6 / 7.5 / 10 / 15 / 15（Easy / Normal / Hard / Oni / Edit）
预留(t) = ceil(9 × floor(c × t) / 8)：t 秒黄条预留的打数
H = 预留(T)，B = Σ min(要求打数, 预留(该气球的时长))，A = 100 × (B + H)
良 = max(10, 10 × ceil((1000000 − A) / (10 × N)))；没有 N 时为 1000000
可 = 良的一半，向下取到 10 分
极分线 = max(1000000, N × 良 + A)；超过 int 上限时取 int.MaxValue
```

- `N`（`JudgeableNotes`）：1–4 号音符与 Kadon。Ad-Lib、地雷不算。
- `B`（`BalloonHits`）：气球与 Kusudama 逐个计入的打数之和。每个最多计入同样时长的黄条预留的打数（Oni 1.5 秒是 25 打）；非正数、时长为负的不计。打数在这以内的普通气球照写的打数算；4 秒要打 999 下这类打不破的气球按同样长的黄条算。官方后来改了这一点（PC/Xbox 版 Ver. 1.3.1.0 起；太鼓の達人 譜面とか Wiki 上旧版、新版的配点都有记录），本式用三张谱的新配点拟合：Rotter Tarmination 裏（N 943，766 打的气球）旧 980 → 新 1060，同曲おに（N 681，20 打与 999 打）1320 → 1460，Don-doko Don-doko Don-doko Don-doko Don-tastic!!! おに（N 611，821 打）1480 → 1610。按这三张谱，Oni 的上限只能在每秒 12.5 到 17.5 打之间；这里取黄条的速率（每秒 16.875 打），其他难度跟着 `c` 变，还没有官方数据核对过。
- `T`（`RollMicroseconds`，微秒）：各黄条 `ScoreDuration` 之和，先求和再取整；负时长的黄条不计。
- 只统计共通部分与每个分歧的达人路线（没有 `#M` 时取顶替它的路线）。`RouteNotes` 另给三条路线各自的 `N`，供魂槽使用。

**长音符计分时长** `ChartNote.ScoreDuration`（`TjaFraction`，微秒，黄条 5／6、气球 7 与 Kusudama 9）在正常解析遍历里算出，与播放用的 `Time`／`EndTime` 互不影响：

- 每拍先取整为 `floor(60000000 / BPM + 1/2)` 微秒，再乘以精确拍数；BPM、`#MEASURE`、`#DELAY` 按原文十进制精确读取，不经过浮点。条内的 `#BPMCHANGE` 分段计算，`#DELAY` 按秒计入，负值照原样。
- 写明的 `8` 不在本小节十六分网格上时，补 `min(该格拍数, 1/12)` 拍，按结尾处的 BPM 换算。被音符或 `#END` 隐式结束的长音符不补。
- 分歧前（或分歧开头、第一个 `#N`／`#E`／`#M` 之前）打开的长音符不能在路线里结束，是错误 `TJA1017`（一个音符只有一个结尾，各路线各自的结尾表示不了）。它可以在 `#BRANCHSTART` 之前结束，或者在各路线里都不结束、到分歧之后再结束，这时三条路线的结尾相同。
- 手工构造的黄条和气球要自己填 `ScoreDuration`，默认为 0（这样的气球不计入 `B`）。
- 精确读数保留 40 位小数（含指数的效果），更多的位四舍五入（远离零）；远超 double 的 17 位有效数字，又让超长小数或极端指数的写法不会拖慢逐格计算或耗尽内存。不报错，播放照常按浮点值生效。
