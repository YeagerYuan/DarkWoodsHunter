using UnityEngine;

namespace DarkWoods
{
    // Trigger volumes intercept weapon traces without obstructing movement or incoming rounds.
    public sealed class NyxTarget : MonoBehaviour
    {
        internal NyxEncounter owner;
        internal int id;
    }
}
