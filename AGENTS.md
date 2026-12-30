# ReiSide 维护与发布

## 原仓库

原作者为 @hyr-fm，原仓库为 https://github.com/hyr-fm/ReiSide ，默认分支为 `main`。在维护者的本地仓库使用 GitHub 账号的 noreply 邮箱提交。首次发布的 v2.0.1 完整包附有两份与 EXE 摘要绑定的 HTML，复测流程见 qa/continuity/README.md。

## 日常同步

- 在原作者的项目中，首次发布后，每次完成修改都应先验证，再用中文提交并推送到已经关联的原仓库。尊重当次用户要求的范围。从 Fork 提交改进按 CONTRIBUTING.md 操作。
- 运行 `.\build.ps1` 并按「编译说明.txt」在独立目录运行 `--test`，改动相关功能时加跑专项测试。确认测试通过，检查 git status、差异和暂存清单，逐项选择本次改动。保留用户的其他工作。
- 仅提交项目源码、运行所需素材、文档及可复用测试。排除聊天、配置、密钥、参考图、私人反馈、绘图提示词、备份、测试输出和本地程序包。推送后对比本地与远程提交。同步失败时保留本地提交，报告阻塞原因，避免强制推送。
- 采纳贡献时，按贡献者意愿在 README 的「制作与贡献」、CREDITS.txt 和本版 CHANGELOG.md 同时记录署名与具体改进。CREDITS.txt 会编入「设置 → 关于」。保留作者记录。

## 版本升级

- 每次发版均保留非商业许可及侵权责任条款、首页下载前的醒目提示、发行说明开头的声明、Windows 包使用说明中的许可全文和「设置 → 关于」的离线许可。使用打包脚本分别生成 GitHub、Gitee 两套材料，按站点核对链接。Gitee 手动发布时粘贴对应的发行说明全文。发布后逐站核对，勿覆盖历史附件。

- 同步更新 src/Program.cs 的 AssemblyVersion、Shell.cs 的显示版本、build.ps1 的输出路径、使用与编译说明、README 的版本号与 Windows 下载链接和相关测试。CHANGELOG.md 按最新在前的顺序，以 `## vX.Y.Z` 为标题记录变化和贡献。
- 在新的本地输出目录执行 `.\qa\continuity\Package.ps1 -BuildTag vX.Y.Z -ArchiveFolder .\archives\vX.Y.Z`。验证通过后提交并推送代码，在该提交创建并推送对应的带注释版本标签。重试时确认标签指向，保留已有历史。
- 标签推送触发 .github/workflows/release.yml。跟踪至结束，核实 Release 的标签、说明和 Windows 附件。若已有同名草稿或附件先核对其内容，避免重复发布。
