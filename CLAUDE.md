@AGENTS.md

# Claude 调度 Codex 的约定

本机装有 Codex CLI（随 ChatGPT.app 附带，路径 `/Applications/ChatGPT.app/Contents/Resources/codex-cli/bin/codex`，已用 Peter 的 ChatGPT 账号登录；Codex 侧也接了 unityMCP）。Claude 可以把重复性、机械性的活交给 Codex，自己负责拆任务、写说明和审核结果。

## 什么时候交给 Codex
- 适合：批量摆放或批量修改场景物体、成批的重复脚本或配置修改、按固定模式生成大量相似代码或数据、机械性改名与重构、跑一遍检查并汇总结果。
- 不适合：需要 Peter 拍板的设计决定、跨很多系统的架构改动、改 `新手教程关.unity` 布局（除非 Peter 明确要求）。
- Peter 说“让 Codex 做 / 交给 Codex”时，就按下面流程派给 Codex。

## 怎么调用
1. 写任务说明，存成 `.claude/codex-runs/brief-<主题>.md`：目标、允许改的文件或目录、禁止碰的文件、完成标准、自检方法。说得越具体，返工越少。
2. 用 Bash **后台运行**（`run_in_background: true`），任务常要跑几分钟：
   ```bash
   .claude/scripts/codex-task.sh -f .claude/codex-runs/brief-<主题>.md
   ```
   - 只读分析或审查：加 `--read-only`
   - 需要在 Unity 编辑器里摆放或改场景：加 `--unity`（Codex 通过 MCP for Unity 操作；Unity 要开着且 MCP 桥已连接，Claude 自己的 unityMCP 能用时 Codex 就能用）。这期间 Claude 不要同时操作编辑器；场景改完让 Codex 保存，再由 Claude 检查。
   - 需要更强推理：加 `--effort medium` 或 `--effort high`（默认沿用 `~/.codex/config.toml`）
   - 脚本会自动在说明前加通用规则（只改允许范围、不碰 git、做完用中文汇报）。
3. 跑完脚本会打印 Codex 的最后回复；完整记录在 `.claude/codex-runs/<时间戳>.log`（该目录不进 git）。

## 审核（Claude 必做，不能直接转述 Codex 的汇报）
- 用 `git status` / `git diff` 看实际改动，确认没越界，特别留意未授权的 `Assets` 文件和 `.unity` / `.prefab` 的大面积变动。
- 有 C# 改动：用 unityMCP 的 `read_console` 确认编译无错误，必要时进 PlayMode 验证。
- 不合格：把具体问题写进新的任务说明再派一轮，或自己修；需要回退时只回退 Codex 改过的那些文件。
- Codex 不提交 git；提交、推送和 `DEVLOG.md` 仍按 AGENTS.md 与 Peter 的要求由 Claude 处理。

## 注意
- Codex 和 Claude 共用同一个工作区：同一时间不要让两边改同一批文件，也不要同时通过 unityMCP 操作 Unity 编辑器。
- 不要把账号、密码、密钥写进任务说明。Codex 登录失效时，请 Peter 自己在终端运行上面路径的 `codex login`。
