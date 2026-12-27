using UnityEngine;

namespace DarkWoods
{
    // Only the two visual axles move. EnemyBolt owns collision, heading and lifetime.
    [DisallowMultipleComponent]
    public sealed class GroundDroneVisual : MonoBehaviour
    {
        public Material blue;
        public MeshRenderer chassis, first, second;
        bool sweeper;

        internal static GroundDroneVisual Mount(Transform parent, bool furnace, int color)
        {
            var prefab = Resources.Load<GroundDroneVisual>(furnace ? "P15/Sweeper" : "GroundRat");
            var model = Instantiate(prefab, parent, false);
            model.sweeper = furnace;
            if (color == 1)
                model.chassis.sharedMaterial = model.first.sharedMaterial = model.second.sharedMaterial = model.blue;
            return model;
        }

        internal void Roll(float distance)
        {
            if (sweeper)
            {
                float angle = 510f * Time.deltaTime;
                first.transform.Rotate(Vector3.up, angle, Space.Self);
                second.transform.Rotate(Vector3.up, -angle, Space.Self);
            }
            else
            {
                first.transform.Rotate(Vector3.right, distance * Mathf.Rad2Deg / .06f, Space.Self);
                second.transform.Rotate(Vector3.right, distance * Mathf.Rad2Deg / .042f, Space.Self);
            }
        }
    }
}
