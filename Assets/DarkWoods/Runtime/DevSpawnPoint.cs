using UnityEngine;
namespace DarkWoods
{
    [AddComponentMenu("DarkWoods/调试出生点")]
    public class DevSpawnPoint : MonoBehaviour
    {
        public string spawnId, spawnLabel;
        public int sortOrder;
#if UNITY_EDITOR
        void OnValidate(){
            UnityEditor.EditorApplication.delayCall-=EnsureUniqueId;
            UnityEditor.EditorApplication.delayCall+=EnsureUniqueId;
        }
        void EnsureUniqueId(){
            if(!this || Application.isPlaying || UnityEditor.EditorUtility.IsPersistent(this) || !gameObject.scene.IsValid() || !gameObject.scene.isLoaded)return;
            if(!string.IsNullOrWhiteSpace(spawnId)){
                bool duplicate=false;
                foreach(var other in FindObjectsByType<DevSpawnPoint>(FindObjectsInactive.Include,FindObjectsSortMode.InstanceID)){
                    if(other==this)break;
                    if(other.gameObject.scene==gameObject.scene && other.spawnId==spawnId){duplicate=true;break;}
                }
                if(!duplicate)return;
            }
            spawnId=System.Guid.NewGuid().ToString("N");
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
        void OnDrawGizmos(){
            Gizmos.color=Color.cyan; Gizmos.DrawWireSphere(transform.position,.28f);
            var tip=transform.position+transform.forward;
            Gizmos.DrawLine(transform.position,tip);
            foreach(int sign in new[]{-1,1})Gizmos.DrawLine(tip,tip-transform.forward*.3f+transform.right*sign*.17f);
        }
#endif
    }
}
