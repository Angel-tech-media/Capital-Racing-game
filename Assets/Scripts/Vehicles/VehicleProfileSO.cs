using UnityEngine;

namespace AbujaRush.Vehicles
{
    [CreateAssetMenu(fileName = "VehicleProfile", menuName = "Abuja Rush/Vehicle Profile")]
    public class VehicleProfileSO : ScriptableObject
    {
        [Header("Identity")]
        public string vehicleName = "Zuma GT-R";
        public string manufacturer = "Zuma Motors Abuja";
        public string vehicleClass = "HYPER";
        public bool unlockedByDefault = true;

        [Header("Performance & Handling")]
        public float acceleration = 36f;
        public float maxSpeed = 46f;
        public float nitroMaxSpeed = 62f;
        public float maxReverseSpeed = 15f;
        public float brakingStrength = 42f;
        public float steeringSpeed = 56f;
        public float driftSteeringMultiplier = 1.75f;
        public float driftLateralSlip = 14f;
        public float nitroCapacity = 4.5f;

        [Header("Visual Livery")]
        public Color bodyColor = new Color(0.02f, 0.68f, 0.34f);
        public Color stripeColor = Color.white;
        public Color underglowColor = new Color(0.05f, 1f, 0.55f);
    }
}
