using UnityEngine;
using AbujaRush.Core;

namespace AbujaRush.Racing
{
    public enum RaceCategoryMode
    {
        Classic = 0, // Clean 6-car race, no weapons or police
        MadMax = 1   // Cars, Bikes, Keke, Danfo, leg kicks, bottles, swarm bikes & Police/FRSC chase
    }

    public static class AbujaRaceCategoryState
    {
        public static RaceCategoryMode ActiveCategory = RaceCategoryMode.MadMax;
        public static bool IsMadMax => ActiveCategory == RaceCategoryMode.MadMax;
    }

    /// <summary>
    /// Asphalt-style glowing Nitro bottle pickup placed along the F1 circuit.
    /// </summary>
    public class AbujaNitroPickup : MonoBehaviour
    {
        public float nitroRefillFraction = 0.45f;
        public bool isFullGoldBottle = false;
        private float respawnTimer;
        private Renderer[] renderers;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>();
        }

        void Update()
        {
            if (respawnTimer > 0f)
            {
                respawnTimer -= Time.deltaTime;
                if (respawnTimer <= 0f)
                    SetVisible(true);
                return;
            }
            transform.Rotate(0f, 110f * Time.deltaTime, 0f, Space.World);
        }

        void OnTriggerEnter(Collider other)
        {
            if (respawnTimer > 0f) return;
            var player = other.GetComponentInParent<PlayerCarController>();
            if (player != null)
            {
                player.AddNitroFraction(isFullGoldBottle ? 1.0f : nitroRefillFraction);
                AsphaltArcadeManager.Instance?.ShowArcadePopup(
                    isFullGoldBottle ? "<color=#ffd700>⚡ MAX NITRO BOTTLE!</color>" : "<color=#00e5ff>⚡ +NITRO PICKUP</color>", 1.2f);
                AbujaHaptics.PulseTap();
                respawnTimer = 10f;
                SetVisible(false);
            }
        }

        void SetVisible(bool vis)
        {
            if (renderers == null) return;
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].enabled = vis;
        }
    }

    /// <summary>
    /// Asphalt-style Jump Ramp ("plane") trigger that launches vehicles into airtime.
    /// </summary>
    public class AbujaRampTrigger : MonoBehaviour
    {
        public float launchUpSpeed = 13.5f;
        private float cooldown;

        void Update()
        {
            if (cooldown > 0f) cooldown -= Time.deltaTime;
        }

        void OnTriggerEnter(Collider other)
        {
            if (cooldown > 0f) return;
            var player = other.GetComponentInParent<PlayerCarController>();
            if (player != null)
            {
                cooldown = 1.0f;
                player.TriggerRampJump(launchUpSpeed);
            }
        }
    }

    /// <summary>
    /// Thrown bottle (Keke) or conductor object (Danfo) in Mad Max mode.
    /// </summary>
    public class AbujaThrownProjectile : MonoBehaviour
    {
        private GameObject owner;
        private Vector3 velocity;
        private float life = 2.6f;
        private bool isBottle;

        public static void Spawn(GameObject ownerObj, Vector3 startPos, Vector3 dir, bool bottle)
        {
            GameObject go = GameObject.CreatePrimitive(bottle ? PrimitiveType.Cylinder : PrimitiveType.Cube);
            go.name = bottle ? "ThrownBottle" : "ConductorObject";
            go.transform.position = startPos;
            go.transform.localScale = bottle ? new Vector3(0.22f, 0.34f, 0.22f) : new Vector3(0.36f, 0.28f, 0.36f);
            Collider c = go.GetComponent<Collider>();
            c.isTrigger = true;

            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(s);
            m.color = bottle ? new Color(0.12f, 0.85f, 0.25f) : new Color(0.85f, 0.32f, 0.12f);
            go.GetComponent<Renderer>().sharedMaterial = m;

            var proj = go.AddComponent<AbujaThrownProjectile>();
            proj.owner = ownerObj;
            proj.velocity = dir.normalized * 48f + Vector3.up * 4.5f;
            proj.isBottle = bottle;
        }

        void Update()
        {
            life -= Time.deltaTime;
            if (life <= 0f) { Destroy(gameObject); return; }
            velocity += Vector3.down * 14f * Time.deltaTime;
            transform.position += velocity * Time.deltaTime;
            transform.Rotate(420f * Time.deltaTime, 260f * Time.deltaTime, 0f);
            if (transform.position.y < -0.5f) Destroy(gameObject);
        }

        void OnTriggerEnter(Collider other)
        {
            if (owner != null && other.transform.IsChildOf(owner.transform)) return;

            var rival = other.GetComponentInParent<RivalCarAI>();
            if (rival != null)
            {
                rival.TriggerCrash(velocity.normalized);
                AsphaltArcadeManager.Instance?.ShowArcadePopup(
                    isBottle ? "<color=#55ff77>🍾 BOTTLE SMASH! RIVAL SPUN OUT!</color>" : "<color=#ffaa22>💥 CONDUCTOR HIT!</color>", 1.5f);
                Destroy(gameObject);
                return;
            }

            var player = other.GetComponentInParent<PlayerCarController>();
            if (player != null)
            {
                player.ApplyMadMaxHit(velocity.normalized * 8f);
                AsphaltArcadeManager.Instance?.ShowArcadePopup(
                    isBottle ? "<color=#ff5555>🍾 BOTTLE HIT BY KEKE!</color>" : "<color=#ff7722>💥 HIT BY DANFO CONDUCTOR!</color>", 1.4f);
                Destroy(gameObject);
            }
        }
    }

    /// <summary>
    /// Temporary swarm biker called by a Superbike in Mad Max mode to harass nearby rivals.
    /// </summary>
    public class AbujaSwarmBiker : MonoBehaviour
    {
        private Vector3[] waypoints;
        private int wpIdx;
        private float life = 6.5f;
        private GameObject owner;

        public static void SpawnSwarm(GameObject caller, Vector3 origin, Quaternion rot, Vector3[] wps, int startWp)
        {
            Vector3 right = rot * Vector3.right;
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "SwarmBiker";
                go.transform.SetPositionAndRotation(origin + right * (side * 2.6f), rot);
                go.transform.localScale = new Vector3(1.1f, 0.7f, 2.2f);
                Collider c = go.GetComponent<Collider>();
                if (c != null) c.isTrigger = true;
                SupercarMeshBuilder.Build(go.transform, new Color(0.15f, 0.16f, 0.20f), new Color(1f, 0.35f, 0.08f), new Color(1f, 0.35f, 0.08f), false, VehicleKind.Superbike);

                var sb = go.AddComponent<AbujaSwarmBiker>();
                sb.waypoints = wps;
                sb.wpIdx = Mathf.Clamp(startWp, 0, wps != null && wps.Length > 0 ? wps.Length - 1 : 0);
                sb.owner = caller;
            }
        }

        void Update()
        {
            life -= Time.deltaTime;
            if (life <= 0f || waypoints == null || waypoints.Length == 0) { Destroy(gameObject); return; }

            Vector3 target = waypoints[wpIdx];
            Vector3 dir = target - transform.position;
            dir.y = 0f;
            if (dir.magnitude < 12f) wpIdx = (wpIdx + 1) % waypoints.Length;

            if (dir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), 10f * Time.deltaTime);
            }
            transform.position += transform.forward * 49f * Time.deltaTime;
        }

        void OnTriggerEnter(Collider other)
        {
            if (owner != null && other.transform.IsChildOf(owner.transform)) return;
            var rival = other.GetComponentInParent<RivalCarAI>();
            if (rival != null)
            {
                rival.TriggerCrash(transform.forward);
                Destroy(gameObject);
                return;
            }
            var player = other.GetComponentInParent<PlayerCarController>();
            if (player != null)
            {
                player.ApplyMadMaxHit(transform.right * 7f);
                AsphaltArcadeManager.Instance?.ShowArcadePopup("<color=#ff7722>🏍️ BIKER SWARM BOX-IN!</color>", 1.2f);
                Destroy(gameObject);
            }
        }
    }

    /// <summary>
    /// Nigeria Police (NPF) and FRSC Road Safety pursuit vehicles that chase racers in Mad Max mode.
    /// </summary>
    public class AbujaMadMaxPursuitAI : MonoBehaviour
    {
        public bool isFrsc;
        public Vector3[] waypoints;
        private int wpIdx;
        private Light sirenL;
        private Light sirenR;
        private PlayerCarController player;
        private float hitCooldown;

        public static void SpawnPursuitUnit(bool frsc, Vector3 spawnPos, Quaternion rot, Vector3[] wps, int startWp)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = frsc ? "FRSC_RoadSafety_Chase" : "NPF_Police_Chase";
            go.transform.SetPositionAndRotation(spawnPos, rot);
            go.transform.localScale = new Vector3(1.8f, 0.8f, 3.8f);
            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;

            Color bodyCol = frsc ? new Color(0.95f, 0.96f, 0.98f) : new Color(0.08f, 0.14f, 0.28f);
            Color stripeCol = frsc ? new Color(0.92f, 0.42f, 0.06f) : new Color(0.02f, 0.62f, 0.28f);
            Color glowCol = frsc ? new Color(1f, 0.55f, 0f) : new Color(0.1f, 0.45f, 1f);
            SupercarMeshBuilder.Build(go.transform, bodyCol, stripeCol, glowCol, false, VehicleKind.Supercar);

            var ai = go.AddComponent<AbujaMadMaxPursuitAI>();
            ai.isFrsc = frsc;
            ai.waypoints = wps;
            ai.wpIdx = startWp;
            ai.BuildSirenBar(go.transform);
        }

        void BuildSirenBar(Transform parent)
        {
            GameObject lGo = new GameObject("SirenL");
            lGo.transform.SetParent(parent, false);
            lGo.transform.localPosition = new Vector3(-0.35f, 0.85f, 0f);
            sirenL = lGo.AddComponent<Light>();
            sirenL.type = LightType.Point;
            sirenL.color = isFrsc ? new Color(1f, 0.55f, 0f) : Color.red;
            sirenL.range = 14f;
            sirenL.intensity = 4f;

            GameObject rGo = new GameObject("SirenR");
            rGo.transform.SetParent(parent, false);
            rGo.transform.localPosition = new Vector3(0.35f, 0.85f, 0f);
            sirenR = rGo.AddComponent<Light>();
            sirenR.type = LightType.Point;
            sirenR.color = Color.blue;
            sirenR.range = 14f;
            sirenR.intensity = 4f;
        }

        void Update()
        {
            if (sirenL != null && sirenR != null)
            {
                bool flash = Mathf.FloorToInt(Time.time * 8f) % 2 == 0;
                sirenL.intensity = flash ? 6f : 0.4f;
                sirenR.intensity = flash ? 0.4f : 6f;
            }

            if (player == null) player = FindFirstObjectByType<PlayerCarController>();
            if (player == null || !player.controlsEnabled || waypoints == null || waypoints.Length == 0) return;

            if (hitCooldown > 0f) hitCooldown -= Time.deltaTime;

            Vector3 target = waypoints[wpIdx];
            float distToPlayer = Vector3.Distance(transform.position, player.transform.position);
            if (distToPlayer < 45f)
                target = Vector3.Lerp(target, player.transform.position, 0.55f);

            Vector3 dir = target - transform.position;
            dir.y = 0f;
            if (Vector3.Distance(transform.position, waypoints[wpIdx]) < 14f)
                wpIdx = (wpIdx + 1) % waypoints.Length;

            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), 8f * Time.deltaTime);

            float chaseSpeed = distToPlayer > 60f ? 52f : 43f;
            transform.position += transform.forward * chaseSpeed * Time.deltaTime;

            if (distToPlayer < 3.6f && hitCooldown <= 0f)
            {
                hitCooldown = 2.5f;
                if (player.IsNitroActive)
                {
                    AsphaltArcadeManager.Instance?.ShowArcadePopup(isFrsc ? "<color=#00e5ff>🚔 DODGED FRSC!</color>" : "<color=#00e5ff>🚓 SHOOK POLICE!</color>", 1.2f);
                }
                else
                {
                    player.ApplyMadMaxHit((player.transform.position - transform.position).normalized * 10f);
                    AsphaltArcadeManager.Instance?.ShowArcadePopup(isFrsc ? "<color=#ff9922>🚨 FRSC ROAD SAFETY INTERCEPT!</color>" : "<color=#ff4444>🚓 POLICE RAMMED YOU!</color>", 1.4f);
                }
            }
        }
    }
}
