# 米泡 · MipaoPet

一只住在 Windows 桌面上的鲸鱼娘。不开网络也能陪你吃饭、提醒休息。非官方个人项目。

**[下载 Windows 安装程序](https://github.com/felix1919810/MipaoPet/releases/latest/download/Mipao-Setup.exe)** · [完整压缩包](https://github.com/felix1919810/MipaoPet/releases/latest/download/Mipao-Windows.zip) · [使用说明](使用说明.txt)

![害羞、抱抱和转圈](docs/moods.png)

## v1.9.1 动画与读写

输入「给我加油」或右键选择同名动作，米泡会交替挥动拳头。放映室增加加油预览；调整贴边探头的过渡、吃饭咀嚼和眨眼时机。保留 v1.9.0 的 DSH 读写工作区。

## v1.8.0 用量与余额

打开「设置 → 用量」，或者在线聊天时点击昵称下方的峰谷标记。页面只在打开或手动刷新时，用当前已保存的 API Key 或环境变量调用 [DeepSeek 余额接口](https://api-docs.deepseek.com/zh-cn/api/get-user-balance/)，显示账户币种、总余额、充值与赠送余额；不向 DSH 查询、不发送对话、不把余额落盘。

本机按密钥分开统计，升级前的消费不能补算。聊天、截图、陪看、主动问候、重试和测试连接只要收到有效 usage 就会计入。取消、断网或缺失 usage 的调用可能未计入，不含 DSH 或其他客户端的消费。统计汇总由当前 Windows 用户加密保存到 usage.bin；不会记录聊天正文或原始密钥。清空聊天不清空用量，卸载会删除统计。

依据 [Flash 价格表](https://api-docs.deepseek.com/zh-cn/quick_start/pricing/) 和响应创建时间（缺失时按收到时间）估算人民币费用，单独核算命中缓存的输入、未命中的输入和输出，不重复加算推理 token。按北京时间计算日/月和峰谷，节假日参考 2026、[2027 年放假安排](https://www.forestry.gov.cn/lyj/1/szxx/20261105/695102.html)。内置价格不是实时账单，调价、节假日口径和跨时段结算可能有差异，以官方账单为准。

## v1.7.1 更新修复

修复米泡运行中更新后误读旧版本、撤销安装的问题。v1.6.0 / v1.7.0 若提示「安装阶段：文件格式、长度或跳转地址不符合要求」，请从托盘退出，直接运行新版 Mipao-Setup.exe 覆盖安装一次。不要先卸载，原有昵称、密钥和陪伴记录会保留。旧版「导入 ZIP」使用相同的安装逻辑，遇到此问题请改用安装程序。

## v1.7.0 动作和说话气泡

在「设置 → 陪伴」可开关说话气泡并试播。和她贴贴、抱抱、喂饭时，气泡里的台词会跟着动作变。左击气泡聊天，右击收起。在线文字回复预览默认关闭，不在气泡中展示截图分析或 DSH 报告。

用 `powershell.exe -NoProfile -File .\build.ps1 -Preview` 单独构建到 `build\preview-bubbles`，不会打包到正式发布目录。再运行 `powershell.exe -NoProfile -File tools\Animate.ps1 -Reels` 生成 5 秒动图。生成的 Mipao-Studio.exe 直接打开放映室；完整桌宠也可用 `Mipao.exe --studio` 或右键菜单进入。两者是同一程序的不同入口。

三组新图集各 12 格，来自本项目现有形象的生成式扩展。吃饭、抱抱、比心、左右探头按动作时钟播放；待机、睡觉、转圈等仍使用原有动画。拖动后松手会回弹。测试完整桌宠前请退出旧实例；完整版本沿用本机配置，独立放映室不加载聊天和凭据。

## 先来试试

- Windows 10 / 11，.NET Framework 4.8。双击 Mipao-Setup.exe，确认后安装至当前账户。桌面提供启动和卸载快捷方式。
- 单击贴贴，双击聊天，右键设置。拖到边缘探头。试试「转圈」「抱抱」「藏饭碗」「25分钟后提醒我喝水」。
- 试试「脸红」「眨眼」「惊讶」。说话时嘴型跟着文字节奏变化，遇到标点会停顿，不会播放语音。普通害羞和藏饭碗是两套动作。
- Ctrl + Alt + M 聊天；Ctrl + Alt + S 框选截图。先预览，确认后才发送。
- 设置 → 更新线路 → 一键更新。默认自动切换：GitHub → gh-proxy.com → ghproxy.net，可手选单条线路并记住。后两条为第三方下载代理，检查版本和下载安装包都走所选线路。签名不匹配会停止，不会通过换线跳过验证。
- 「检测线路」实际下载和验签但不安装。每次检测或更新都重新读取 Windows 系统代理；网络失败时在同一线路尝试签名 ZIP，签名异常直接停止。设置页显示失败阶段、HTTP 状态或网络异常、下载进度。「浏览器下载」使用所选线路（自动模式为 GitHub）；托盘退出后解压运行安装包，不必卸载。
- 只接收本仓库最新正式版，不跟踪每次提交。安装后当前会话继续，托盘退出并重新打开生效。v1.2.1 及更早的版本需先手动升级一次。若 v1.3.0 提示 GitHub 限流，可手动安装 v1.3.1 或更高版本。

![离线聊天和动作](docs/preview.png)

## 电脑助手（v1.5.0）

在「陪伴」「在线」或未选目录的「DSH 读写」中直接输入：关闭微信、打开浏览器、打开下载文件夹、帮我把音量调到30%、帮我看看电脑为什么卡。这几类明确指令由本机接管，点「确认执行」才运行；卡片 45 秒过期。微信按正常关闭窗口处理，可能仍在托盘；不会强杀进程。浏览器打开必应。音量只改默认播放设备，不取消静音。性能数据不上传。

「在线」还可以让模型推荐上述固定动作，客户端会检查本轮文字中的目标和参数，不解释模型给出的脚本、路径或链接。截图和主动陪伴的回答不会触发确认卡。试试「截个图看看这个报错」或「半小时后提醒我喝水」。截图需手动框选并确认发送。

## 连接和数据

默认离线。在线模式使用个人 DeepSeek API Key（设置或 DEEPSEEK_API_KEY）。服务可能计费。普通请求附最近 6 轮在线文本、称呼、小本子、上次心情及本地时间。AI 只从预置动画选择动作，不能用动作字段执行指令。

仅当服务明确结束但回复为空白时，普通在线文字聊天会自动重试一次，可能额外计费。截图、主动关心、DSH 任务、网络超时和主动停止不会自动重试。

「记住 明天要考试」或 AI 提出的记忆会显示确认卡片，点「记下来」才写入小本子；设置中可以编辑或删除记忆。当前账户下的 key.bin 和 diary.bin 使用 Windows DPAPI 加密，宠物昵称为本地文本。聊天记录不写入桌宠配置。主动 AI 消息需另行开启，在在线模式白天最多 3 次/天、间隔至少 60 分钟，不自动截屏。可分别关闭主动陪伴与主动 API。

DSH 是独立可选入口。设置 → 连接 → DSH → **选文件**，可指定 `DeepSeek Harness.exe`；也可点 **选安装目录**，选择含主程序与 `resources` 的目录或含 dsh.cmd、dsh-desktop 的目录。也可直接粘贴路径并按回车。自动识别检查 PATH、运行中的桌面程序、常见 Windows 安装登记和安装目录。[官方 Electron 启动方式](https://github.com/deepseek-ai/deepseek-harness/blob/master/apps/desktop/cli/dsh.cmd)使用 `resources/app.asar` 内置的命令入口。仅子进程使用 Node 模式，不直接运行批处理。选中后可点「测试入口」：确认后查询 headless 帮助，不发模型请求。若移动过安装位置，可点「恢复自动识别」。识别到启动程序不等同于 headless 模式已有凭据。选定目录、核对任务并确认后以工作区读写权限提交，不附带小本子、历史对话或截图。第三方服务与工具可能保存记录。

**读写任务**：在「DSH 读写」选可信目录。目录在本次运行中保留，收起聊天、切换标签不会清空。点击「打开」查看文件，点「清除」仅取消选择。每条任务单独确认，使用 workspace-write，不再逐条勾选写入。权限由 DSH 实施，不是米泡提供的文件隔离；工作区配置、工具、凭据、联网及计费均受本机 DSH 影响。只在已备份的独立目录使用，中断时请先核对文件。设置 → 连接 → 实测 DSH 读写：用 DSH 保存的凭据在临时目录进行一次真实任务，核对文件的创建和修改结果，可能计费。

**限时陪看**：在线 → 陪看，明确同意并框选后，首帧和显著变化的固定区域图像发送给 DeepSeek，约每 8 秒检查一次，最多 12 次请求或 5 分钟。与单次截图和主动问候分开，画面不附带聊天、记忆，不自动执行操作。选区上方的弹窗也可能被看到，请勿选敏感内容。点击停止、打开设置、收起窗口或切换模式即停止，已提交的内容不能撤回。

**离线升级**：设置 → 更新 → 导入 ZIP。仅支持从 v1.6.0 起包含签名清单的官方发行包，导入只验证并使用根目录安装程序，不解压或执行包内其他文件。旧版首次可先退出，解压官方包并运行安装程序覆盖安装。

**桌面能聊天，命令行却报缺少凭据？** 在「DSH 读写」勾选「使用 DSH 已保存的凭据」再发送。按 [DSH 的 headless 凭据说明](https://github.com/deepseek-ai/deepseek-harness/blob/master/packages/bundle/headless/README.zh.md#credentials)，米泡仅在手动确认后通过 `--patch` 临时启用三个认证组件，DSH 自行解析已保存凭据（优先于环境）。临时 YAML 只含开关，任务结束后清理，不编辑 DSH 的配置，不读取 DSH 的密钥或传递米泡保存的 Key。切换出任务模式、更改入口或重启米泡后恢复未勾选。未勾选保持原 CLI 配置；失败不自动重试。

## 构建及自测

在 64 位 Windows PowerShell 5.1 中运行：

```powershell
.\build.ps1
.\build\Mipao.exe
```

使用 Windows 自带 .NET Framework 编译器和 WPF。构建会先执行 --check；包括本地对话、动作锚点、贴边方向、昵称、记忆、限流和签名拒绝测试。不需要生产密钥。安装程序位于 release。角色图基于用户提供的参考图生成，项目未声明第三方品牌授权。

## 维护者发布

1. 修改 src/Main.cs 中 AssemblyVersion（例 1.9.1.0），同步说明，提交并推送 main。
2. 在初次签名的 Windows 用户和机器上，依次运行 `powershell.exe -NoProfile -File build.ps1` 和 `powershell.exe -NoProfile -File tools\Sign.ps1`。不要再次初始化密钥。
3. 打开 [新建 Release](https://github.com/felix1919810/MipaoPet/releases/new)，使用匹配的标签 v1.9.1，上传同一次构建的 Mipao-Setup.exe、Mipao-Setup.exe.sig、Mipao-update.txt、Mipao-zip.txt 和 Mipao-Windows.zip，设为最新正式版。不要复用旧标签或覆盖既有资产。
4. 发布后执行安装程序的 --probe-release 检查，退出码 0 表示客户端读取到了匹配版本并验证了公开安装包签名。再分别使用 `--probe-release mirror1`、`--probe-release mirror2` 和 `--probe-release auto` 检查线路。用 `--probe-zip direct` 或 `--probe-zip mirror1`、`--probe-zip mirror2` 单独检查 ZIP。上述命令均不安装。
5. 可用 `powershell.exe -NoProfile -File tools\Test-Upgrade.ps1 -Previous 旧版安装包路径` 检查拒绝篡改和替换旧文件。签名后运行 `powershell.exe -NoProfile -File tools\Test-UpdateNetwork.ps1` 模拟 HTTP 403、HTML、超时和篡改。

更新源固定为本仓库的 GitHub Releases。加速线路从最新正式版读取 Mipao-update.txt（ASCII：版本|SHA-256|Base64 签名）。它使用和安装包相同的签名；验签后才接受版本，再核验下载的安装包。备用 Mipao-zip.txt 在相同的三段后追加 ZIP 哈希与 ZIP 签名；先验证压缩包，再仅读取根目录的安装程序并独立验签。代理可能缓存旧版本，不保证同步时效。客户端内置公开验签密钥，校验仓库、标签、文件名及 SHA-256 绑定的 RSA 签名，拒绝降级。这不是 Windows Authenticode 签名。上次安装备份为 %LOCALAPPDATA%\MipaoPet\Mipao.previous。如需恢复，先退出桌宠，将现版另存，把备份恢复为 Mipao.exe。

**签名私钥只保存在首次发布机器的 Windows 当前用户密钥容器，不在仓库中，不可导出。** 不要删除该用户配置或重建密钥；更换机器前需要用旧密钥发布信任新密钥的过渡版本。丢失密钥后用户需手动安装新的可信版本。
