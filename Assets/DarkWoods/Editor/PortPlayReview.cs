#if UNITY_EDITOR_WIN
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System;
using System.Runtime.InteropServices;
namespace DarkWoods.EditorTools
{
    // Run only through a menu command. Never open or save a replacement scene in edit mode.
    internal static class PortPlayReview
    {
        const string Key="DarkWoods.PortReview.Start";
        [StructLayout(LayoutKind.Sequential)]
        struct Memory
        {
            public uint size, load;
            public ulong total, physical, limit, commit, address, available, reserved;
        }
        [DllImport("kernel32.dll")]
        static extern bool GlobalMemoryStatusEx(ref Memory status);
        public static long Available
        {
            get {
                var info=new Memory{size=(uint)Marshal.SizeOf<Memory>()};
                if(!GlobalMemoryStatusEx(ref info))throw new InvalidOperationException("内存读取失败");
                return (long)Math.Min(info.commit,info.physical)>>20;
            }
        }
        public static void Prepare(string path)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||Application.isBatchMode)
                throw new InvalidOperationException("只在编辑器非播放时使用");
            if(PrefabStageUtility.GetCurrentPrefabStage()!=null)throw new InvalidOperationException("请先退出预制体编辑");
            for(int i=0;i<SceneManager.sceneCount;i++)
                if(SceneManager.GetSceneAt(i).isDirty)throw new InvalidOperationException("有未保存场景，未进入测试");
            var target=AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            if(!target)throw new InvalidOperationException(path);
            EditorUtility.UnloadUnusedAssetsImmediate();
            if(Available<1250)throw new InvalidOperationException("当前系统可提交内存或物理内存不足，暂不启动联测");
            var prev=EditorSceneManager.playModeStartScene;
            SessionState.SetString(Key,prev?AssetDatabase.GetAssetPath(prev):"");
            EditorSceneManager.playModeStartScene=target;
        }
        public static void Restore()
        {
            string old=SessionState.GetString(Key,"#");
            if(old=="#")return;
            EditorSceneManager.playModeStartScene=string.IsNullOrEmpty(old)?null:AssetDatabase.LoadAssetAtPath<SceneAsset>(old);
            SessionState.EraseString(Key);
        }
    }
}
#endif
