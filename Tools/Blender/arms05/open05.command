#!/bin/zsh
# Launch a separate Blender session. Keep the user's current Blender file and preferences untouched.
set -eu
base="${0:A:h}"
for app in "$HOME/Library/Application Support/Steam/steamapps/common/Blender/Blender.app" /Applications/Blender.app "$HOME/Applications/Blender.app"; do
  if [[ -x "$app/Contents/MacOS/Blender" ]]; then
    exec /usr/bin/open -n -a "$app" --args --disable-autoexec "$base/双臂_女性_05.blend" --python "$base/双臂面板_05.py"
  fi
done
print '未在常用位置找到 Blender。可以打开「双臂_女性_05.blend」，在脚本工作区运行「05 · 双臂面板.py」。'
exit 1
