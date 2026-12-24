#!/bin/zsh
# Generate a new, fully rigged .blend in an unused directory. Never edit the original.
set -eu
here="${0:A:h}"
studio="${here:h:h}"
original="$studio/双臂_女性_04.blend"
if [[ -f "$here/源/双臂_女性_04.blend" ]]; then
  original="$here/源/双臂_女性_04.blend"
fi
[[ -f "$original" && -f "$here/default.npz" ]] || { print '找不到 04 母版或 default.npz，请确认制作目录完整。'; exit 1; }
blender=''
for app in "$HOME/Library/Application Support/Steam/steamapps/common/Blender/Blender.app" /Applications/Blender.app "$HOME/Applications/Blender.app"; do
  if [[ -x "$app/Contents/MacOS/Blender" ]]; then
    blender="$app/Contents/MacOS/Blender"
    break
  fi
done
[[ -n "$blender" ]] || { print '请确认已安装 Blender 5.3。'; exit 1; }
print '另存 05 臂长试版  /  单位为毫米，输入两段关节中心的距离。'
print '试版从原始母版重建，不会继承另存的造型和动画。'
if (( $# == 2 )); then
  upper="$1"
  lower="$2"
else
  read "upper?肩到肘  [269.38]  "
  read "lower?肘到腕  [233.53]  "
fi
upper="${upper:-269.38}"
lower="${lower:-233.53}"
number='^[0-9]+([.][0-9]+)?$'
if [[ ! "$upper" =~ $number || ! "$lower" =~ $number ]] || (( upper <= 0 || lower <= 0 )); then
  print '请填写正数，小数点用英文句点。'
  exit 1
fi
mkdir -p "$studio/臂长试版"
dest="$(mktemp -d "$studio/臂长试版/上臂${upper}_前臂${lower}_XXXXXX")"
export OUT05="$dest/双臂_女性_05.blend" PANEL05="$dest/双臂面板_05.py"
export WEIGHTS05="$here/default.npz" SIZE05="$upper,$lower" REPORT05="$dest/变形检查.json"
# Resizing must never overwrite a separate master export's pose samples.
unset POSE_DATA05
print "另存到 $dest"
"$blender" -b --factory-startup --disable-autoexec "$original" --python-exit-code 1 -P "$here/build.py" > "$dest/重建.log" 2>&1 || {
  print "重建失败，请查看 $dest/重建.log"
  exit 1
}
cp "$here/open05.command" "$dest/打开双臂工作室_05.command"
chmod +x "$dest/打开双臂工作室_05.command"
print '正在检查骨长、蒙皮和试姿。'
if "$blender" -b --factory-startup --disable-autoexec "$OUT05" --python-exit-code 1 -P "$here/check05.py" > "$dest/检查.log" 2>&1; then
  print "检查通过。请在 $dest 中打开新试版，复查关节轮廓和第一人称取景。"
else
  print "已另存，检查发现问题。请查看 $dest/检查.log 并复查姿势。"
  exit 1
fi
