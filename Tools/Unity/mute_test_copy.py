"""在启动 Unity 前关闭独立测试副本的音频。"""

from pathlib import Path
import re
import sys


def mute_copy(root, clone):
    origin = Path(root).resolve()
    test = Path(clone).resolve()
    audio = test / "ProjectSettings" / "AudioManager.asset"
    source = origin / "ProjectSettings" / "AudioManager.asset"
    if origin == test or origin in test.parents or test in origin.parents:
        raise ValueError("请传入主工程以外的测试副本")
    if audio.resolve() != audio or audio.samefile(source):
        raise ValueError("测试副本不能共用主工程的音频文件或链接")

    original = audio.read_bytes()
    updated = original
    for key, value in [(b"m_Volume", b"0"), (b"m_DisableAudio", b"1")]:
        updated, count = re.subn(
            rb"^  " + key + rb": [^\r\n]*", b"  " + key + b": " + value,
            updated, flags=re.MULTILINE,
        )
        if count != 1:
            raise ValueError(f"测试副本中缺少唯一的 {key.decode()} 配置")

    if updated != original:
        audio.write_bytes(updated)


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit("请提供一个独立的 Unity 测试副本路径")
    mute_copy(Path(__file__).resolve().parents[2], sys.argv[1])
    print("测试副本音频已关闭", flush=True)
