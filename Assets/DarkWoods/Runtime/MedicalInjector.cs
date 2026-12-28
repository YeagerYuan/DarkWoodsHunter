using UnityEngine;

namespace DarkWoods
{
    // The M7 shares its baked meshes and URP Lit material across treatments.
    [AddComponentMenu("")]
    public sealed class MedicalInjector : MonoBehaviour
    {
        [SerializeField] Transform plunger, gauge, dose;

        internal static MedicalInjector Create(Transform parent)
        {
            var model = Resources.Load<GameObject>("Devices/HandInjector");
            var view = Instantiate(model, parent, false);
            view.name = "红白急救注射器";
            return view.GetComponent<MedicalInjector>();
        }

        internal void Press(float pressure, float delivered)
        {
            plunger.localPosition = Vector3.down * (.0084f * pressure);

            // Anchor the liquid column at the heel of the cartridge. The slider
            // follows the top surface, then stops against the bottom of the slot.
            const float heel = .0478f, columnLength = .0462f, travel = .043f;
            float drop = travel * delivered;
            float used = drop / columnLength;
            gauge.localPosition = Vector3.down * drop;
            dose.localPosition = Vector3.down * (heel * used);
            dose.localScale = new Vector3(1, 1 - used, 1);
        }
    }
}
