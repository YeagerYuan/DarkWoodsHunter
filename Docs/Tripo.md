# Tripo 道具制作

用户可以直接指定外观、数量、实际尺寸和用途。例如「用 Tripo 做一个最长边 0.8 米的旧金属工具箱，带贴图和盒碰撞，导入 Unity，不放进关卡」。

## 连接与任务

- 在开发机上使用 [Tripo Studio 官方 MCP](https://www.tripo3d.ai/product-doc/studio/mcp/mcp-guide)，服务名为 `tripo`。个人账号通过 OAuth 登录，生成按 Studio 额度结算。无需将任何凭据写进工程。第一次配置可执行 `codex mcp add tripo --url https://msapi.tripo3d.ai/mcp`，已配置时只需在授权失效后运行 `codex mcp login tripo`。用 `tripo_list_active_model_tasks` 查询一条即可测试连接。
- 优先复用已有资产。用户指定新生成时，按本次需求选择 `tripo_text_to_model` 或 `tripo_image_to_model`。只上传用户指定用于生成的参考图。按账户可用的模型、贴图与导出条件选择参数。重试、额外版本和后处理可能分别扣费。
- 在本机 `美术素材/Tripo/<道具版本>/` 记录本次生成的 `idempotency_key`、任务编号和模型编号。生成与导出各用独立的键。提交超时先用 `tripo_get_model_task_by_idempotency_key` 查原请求，已有任务用 `tripo_get_model_task` 继续查询。避免因断线、超时或切换对话重复生成。
- 模型成功后用 `tripo_export_model` 导出内嵌贴图的 GLB。由导出任务取得 `export_id`，用 `tripo_get_model_export` 取得临时下载地址，保存到上述本机目录。下载过期可重查同一导出。不要把带签名的网址、回调地址或令牌写进日志。

## 通过 Blender 和 Unity 制作预制体

以下操作由助手在开发时执行。游戏、编辑器启动与资源刷新均不会调用 Tripo。

1. 在工程根目录执行 [转换脚本](../Tools/Blender/tripo_prop.py)。本机 Blender 在 Steam 目录，其他机器替换可执行文件路径。输出目录必须是新目录。

   ```sh
   blender_bin="$HOME/Library/Application Support/Steam/steamapps/common/Blender/Blender.app/Contents/MacOS/Blender"
   dir="$PWD/美术素材/Tripo/工具箱_01"
   "$blender_bin" --background --factory-startup --disable-autoexec --python-exit-code 1 \
     --python Tools/Blender/tripo_prop.py -- "$dir/model.glb" "$dir/Unity"
   ```

2. 确认连接的是 DarkWoodsHunter，编辑模式下通过 Unity MCP 的 `execute_code` 执行 [导入器](../Assets/DarkWoods/Editor/TripoPropImporter.cs)。第三个参数是最长边的米数，最后一个参数决定是否添加盒碰撞，默认关闭。

   ```csharp
   return DarkWoods.EditorTools.TripoPropImporter.Import(
       "美术素材/Tripo/工具箱_01/Unity", "工具箱_01", 0.8f, true);
   ```

3. 在 `Assets/DarkWoods/Game/Prefabs/Tripo/<道具版本>/` 复开预制体，检查底部中心、实际尺寸、朝向、三角面数、材质槽、贴图和碰撞体，给出预览。已有同名目录会拒绝写入。只有用户要求入场时才放置，并遵守各关卡的编辑约定。

这套转换适合标准不透明静态道具，将多个网格合为一个并保留材质槽，采用 URP Lit 底色、切线法线和金属度/光滑度。原始 GLB 留在本机。遇到 Blender 无法读取的压缩扩展先处理本机副本。透明、发光、独立可动部件、角色骨骼、动画和 LOD 需要另行制作或检查。
