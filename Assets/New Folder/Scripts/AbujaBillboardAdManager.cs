using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

[Serializable]
public class BillboardCampaign
{
    public string id;
    public string businessName;
    public string tagline;
    public string slotTag;
    public string imageUrl;
    public string ctaUrl;
    public float rotateSeconds = 8f;
    public string resourceFallback;

    [NonSerialized] public Texture2D texture;
    [NonSerialized] public int impressions;
    [NonSerialized] public float viewSeconds;
}

[Serializable]
public class BillboardManifest
{
    public string remoteManifestUrl;
    public string analyticsEndpoint;
    public BillboardCampaign[] campaigns;
}

[Serializable]
public class CampaignImpressionRecord
{
    public string id;
    public string businessName;
    public int impressions;
    public float viewSeconds;
}

[Serializable]
internal class CampaignAnalyticsPayload
{
    public string packageId;
    public string appVersion;
    public CampaignImpressionRecord[] records;
}

public class AbujaBillboardAdManager : MonoBehaviour
{
    public static AbujaBillboardAdManager Instance { get; private set; }
    public static string RemoteManifestUrl = "";

    private class RegisteredBillboard
    {
        public Renderer renderer;
        public string slotTag;
        public Material material;
        public int activeCampaignListIndex;
        public float slideTimer;
        public float visibleAccum;
        public float impressionCooldown;
    }

    private readonly List<BillboardCampaign> campaigns = new List<BillboardCampaign>();
    private readonly List<RegisteredBillboard> billboards = new List<RegisteredBillboard>();
    private string analyticsEndpoint = "";
    private Texture2D fallbackTexture;
    private PlayerCarController cachedPlayer;
    private float impressionCheckTimer;
    private int lastTimeOfDayApplied = -1;

    public static void EnsureInstance()
    {
        if (Instance != null)
            return;

        GameObject go = GameObject.Find("AbujaBillboardAdManager");
        if (go == null)
            go = new GameObject("AbujaBillboardAdManager");

        AbujaBillboardAdManager mgr = go.GetComponent<AbujaBillboardAdManager>();
        if (mgr == null)
            mgr = go.AddComponent<AbujaBillboardAdManager>();
        Instance = mgr;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        LoadBundledManifestAndTextures();
    }

    void Start()
    {
        if (!string.IsNullOrEmpty(RemoteManifestUrl) &&
            (RemoteManifestUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
             RemoteManifestUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
        {
            StartCoroutine(FetchRemoteManifestAndAds(RemoteManifestUrl));
        }
    }

    void LoadBundledManifestAndTextures()
    {
        campaigns.Clear();

        TextAsset manifestAsset = Resources.Load<TextAsset>("Billboards/manifest");
        BillboardManifest parsed = null;
        if (manifestAsset != null && !string.IsNullOrEmpty(manifestAsset.text))
        {
            parsed = JsonUtility.FromJson<BillboardManifest>(manifestAsset.text);
        }

        string prefsRemote = PlayerPrefs.GetString("AbujaStreetRace_AdManifestUrl", "");
        if (!string.IsNullOrEmpty(prefsRemote))
            RemoteManifestUrl = prefsRemote;
        else if (parsed != null && !string.IsNullOrEmpty(parsed.remoteManifestUrl) && string.IsNullOrEmpty(RemoteManifestUrl))
            RemoteManifestUrl = parsed.remoteManifestUrl;

        if (parsed != null && !string.IsNullOrEmpty(parsed.analyticsEndpoint))
            analyticsEndpoint = parsed.analyticsEndpoint;

        if (parsed != null && parsed.campaigns != null && parsed.campaigns.Length > 0)
        {
            for (int i = 0; i < parsed.campaigns.Length; i++)
            {
                BillboardCampaign c = parsed.campaigns[i];
                if (c == null || string.IsNullOrEmpty(c.id))
                    continue;
                InitializeCampaignRuntime(c);
                campaigns.Add(c);
            }
        }
        else
        {
            AddBuiltInFallbackCampaign("abj_maitama_lounge_01", "Maitama Sky Lounge", "Rooftop Dining & Nightlife", "Billboards/ad_wuse_lounge");
            AddBuiltInFallbackCampaign("abj_jabi_residences_02", "Jabi Lake Residences", "Waterfront Luxury Homes", "Billboards/ad_jabi_estates");
            AddBuiltInFallbackCampaign("abj_hyper_fiber_03", "ABJ Hyper 5G Fiber", "Ultra-Fast Internet Across FCT", "Billboards/ad_abj_fiber");
            AddBuiltInFallbackCampaign("abj_capital_motors_04", "Capital Supercar Hub", "Wuse II Exotic Motors", "Billboards/ad_capital_motors");
        }

        RefreshAllRegisteredBillboards();
    }

    void AddBuiltInFallbackCampaign(string id, string businessName, string tagline, string resPath)
    {
        BillboardCampaign c = new BillboardCampaign
        {
            id = id,
            businessName = businessName,
            tagline = tagline,
            slotTag = "any",
            rotateSeconds = 8f,
            resourceFallback = resPath
        };
        InitializeCampaignRuntime(c);
        campaigns.Add(c);
    }

    void InitializeCampaignRuntime(BillboardCampaign c)
    {
        if (c.rotateSeconds < 3f)
            c.rotateSeconds = 8f;

        c.impressions = PlayerPrefs.GetInt("AbujaAds_Imp_" + c.id, 0);
        c.viewSeconds = PlayerPrefs.GetFloat("AbujaAds_Sec_" + c.id, 0f);

        Texture2D cached = TryLoadCachedTexture(c.id);
        if (cached != null)
        {
            c.texture = cached;
            return;
        }

        if (!string.IsNullOrEmpty(c.resourceFallback))
        {
            Texture2D resTex = Resources.Load<Texture2D>(c.resourceFallback);
            if (resTex != null)
            {
                c.texture = resTex;
                return;
            }
        }

        c.texture = GetFallbackTexture();
    }

    Texture2D TryLoadCachedTexture(string id)
    {
        try
        {
            string cachePath = GetCacheFilePath(id);
            if (!File.Exists(cachePath))
                return null;
            byte[] bytes = File.ReadAllBytes(cachePath);
            if (bytes == null || bytes.Length < 16)
                return null;
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (tex.LoadImage(bytes))
            {
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Trilinear;
                tex.anisoLevel = 8;
                return tex;
            }
            Destroy(tex);
        }
        catch (Exception)
        {
        }
        return null;
    }

    static string GetCacheFilePath(string id)
    {
        string safeId = string.IsNullOrEmpty(id) ? "default_ad" : id.Replace("/", "_").Replace("\\", "_");
        return Path.Combine(Application.persistentDataPath, "BillboardCache", safeId + ".png");
    }

    Texture2D GetFallbackTexture()
    {
        if (fallbackTexture != null)
            return fallbackTexture;

        int w = 256;
        int h = 128;
        fallbackTexture = new Texture2D(w, h, TextureFormat.RGBA32, true);
        Color navy = new Color(0.03f, 0.09f, 0.18f, 1f);
        Color emerald = new Color(0.01f, 0.45f, 0.24f, 1f);
        Color gold = new Color(0.95f, 0.78f, 0.18f, 1f);

        for (int y = 0; y < h; y++)
        {
            float t = (float)y / h;
            for (int x = 0; x < w; x++)
            {
                bool border = x < 6 || x >= w - 6 || y < 6 || y >= h - 6;
                fallbackTexture.SetPixel(x, y, border ? gold : Color.Lerp(navy, emerald, t * 0.85f + (float)x / w * 0.15f));
            }
        }
        fallbackTexture.Apply();
        return fallbackTexture;
    }

    public void RegisterBillboardSurface(Renderer rend, string slotTag = "any")
    {
        if (rend == null)
            return;

        for (int i = billboards.Count - 1; i >= 0; i--)
        {
            if (billboards[i].renderer == null)
                billboards.RemoveAt(i);
            else if (billboards[i].renderer == rend)
                return;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material mat = new Material(shader)
        {
            name = $"Runtime_LiveAdBillboard_{billboards.Count}",
            color = Color.white
        };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.35f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.08f);
        mat.EnableKeyword("_EMISSION");

        rend.material = mat;

        int initialIdx = FindMatchingCampaignIndex(slotTag, billboards.Count);
        RegisteredBillboard slot = new RegisteredBillboard
        {
            renderer = rend,
            slotTag = string.IsNullOrEmpty(slotTag) ? "any" : slotTag,
            material = mat,
            activeCampaignListIndex = initialIdx,
            slideTimer = UnityEngine.Random.Range(1.5f, 4.5f),
            visibleAccum = 0f,
            impressionCooldown = 0f
        };
        billboards.Add(slot);
        ApplyCampaignToSlot(slot, GetCurrentEmissionMultiplier());
    }

    int FindMatchingCampaignIndex(string slotTag, int preferredOrder)
    {
        if (campaigns.Count == 0)
            return -1;

        List<int> matching = new List<int>();
        for (int i = 0; i < campaigns.Count; i++)
        {
            string cTag = campaigns[i].slotTag;
            if (string.IsNullOrEmpty(slotTag) || slotTag == "any" ||
                string.IsNullOrEmpty(cTag) || cTag == "any" ||
                string.Equals(cTag, slotTag, StringComparison.OrdinalIgnoreCase))
            {
                matching.Add(i);
            }
        }

        if (matching.Count == 0)
            return Mathf.Abs(preferredOrder) % campaigns.Count;

        return matching[Mathf.Abs(preferredOrder) % matching.Count];
    }

    int FindNextMatchingCampaignIndex(string slotTag, int currentIdx)
    {
        if (campaigns.Count <= 1)
            return campaigns.Count == 1 ? 0 : -1;

        for (int step = 1; step <= campaigns.Count; step++)
        {
            int candidate = (Mathf.Max(0, currentIdx) + step) % campaigns.Count;
            string cTag = campaigns[candidate].slotTag;
            if (string.IsNullOrEmpty(slotTag) || slotTag == "any" ||
                string.IsNullOrEmpty(cTag) || cTag == "any" ||
                string.Equals(cTag, slotTag, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }
        return (Mathf.Max(0, currentIdx) + 1) % campaigns.Count;
    }

    float GetCurrentEmissionMultiplier()
    {
        if (cachedPlayer == null)
            cachedPlayer = FindFirstObjectByType<PlayerCarController>();

        int tod = cachedPlayer != null ? cachedPlayer.currentTimeOfDayIndex : 2;
        switch (tod)
        {
            case 0: return 0.45f; // Afternoon sun
            case 1: return 1.35f; // Sunset
            case 2: return 1.55f; // Neon night
            default: return 0.85f; // Dawn
        }
    }

    void ApplyCampaignToSlot(RegisteredBillboard slot, float emissionMult)
    {
        if (slot == null || slot.material == null)
            return;

        Texture2D tex = GetFallbackTexture();
        if (slot.activeCampaignListIndex >= 0 && slot.activeCampaignListIndex < campaigns.Count && campaigns[slot.activeCampaignListIndex].texture != null)
        {
            tex = campaigns[slot.activeCampaignListIndex].texture;
        }

        slot.material.mainTexture = tex;
        if (slot.material.HasProperty("_BaseMap"))
            slot.material.SetTexture("_BaseMap", tex);
        if (slot.material.HasProperty("_EmissionMap"))
            slot.material.SetTexture("_EmissionMap", tex);
        if (slot.material.HasProperty("_EmissionColor"))
            slot.material.SetColor("_EmissionColor", Color.white * emissionMult);
    }

    void RefreshAllRegisteredBillboards()
    {
        float emit = GetCurrentEmissionMultiplier();
        for (int i = billboards.Count - 1; i >= 0; i--)
        {
            if (billboards[i].renderer == null)
            {
                billboards.RemoveAt(i);
                continue;
            }
            if (billboards[i].activeCampaignListIndex < 0 || billboards[i].activeCampaignListIndex >= campaigns.Count)
                billboards[i].activeCampaignListIndex = FindMatchingCampaignIndex(billboards[i].slotTag, i);
            ApplyCampaignToSlot(billboards[i], emit);
        }
    }

    void Update()
    {
        if (cachedPlayer == null)
            cachedPlayer = FindFirstObjectByType<PlayerCarController>();

        int tod = cachedPlayer != null ? cachedPlayer.currentTimeOfDayIndex : 2;
        float emit = GetCurrentEmissionMultiplier();
        bool todChanged = (tod != lastTimeOfDayApplied);
        if (todChanged)
            lastTimeOfDayApplied = tod;

        float dt = Time.deltaTime;
        for (int i = billboards.Count - 1; i >= 0; i--)
        {
            RegisteredBillboard slot = billboards[i];
            if (slot.renderer == null)
            {
                billboards.RemoveAt(i);
                continue;
            }

            if (slot.impressionCooldown > 0f)
                slot.impressionCooldown -= Time.unscaledDeltaTime;

            if (todChanged && slot.material != null && slot.material.HasProperty("_EmissionColor"))
                slot.material.SetColor("_EmissionColor", Color.white * emit);

            float rotateInterval = 8f;
            if (slot.activeCampaignListIndex >= 0 && slot.activeCampaignListIndex < campaigns.Count)
                rotateInterval = Mathf.Max(3f, campaigns[slot.activeCampaignListIndex].rotateSeconds);

            slot.slideTimer += dt;
            if (slot.slideTimer >= rotateInterval)
            {
                slot.slideTimer = 0f;
                int nextIdx = FindNextMatchingCampaignIndex(slot.slotTag, slot.activeCampaignListIndex);
                if (nextIdx != slot.activeCampaignListIndex)
                {
                    slot.activeCampaignListIndex = nextIdx;
                    slot.visibleAccum = 0f;
                    ApplyCampaignToSlot(slot, emit);
                }
            }
        }

        if (Time.timeScale > 0.01f)
        {
            impressionCheckTimer += dt;
            if (impressionCheckTimer >= 0.5f)
            {
                impressionCheckTimer = 0f;
                TrackViewableImpressions();
            }
        }
    }

    void TrackViewableImpressions()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return;

        Vector3 camPos = cam.transform.position;
        for (int i = 0; i < billboards.Count; i++)
        {
            RegisteredBillboard slot = billboards[i];
            if (slot.renderer == null || slot.activeCampaignListIndex < 0 || slot.activeCampaignListIndex >= campaigns.Count)
                continue;

            Vector3 center = slot.renderer.bounds.center;
            if ((center - camPos).sqrMagnitude > 145f * 145f)
            {
                slot.visibleAccum = 0f;
                continue;
            }

            Vector3 vp = cam.WorldToViewportPoint(center);
            bool inViewport = vp.z > 0f && vp.x >= 0.02f && vp.x <= 0.98f && vp.y >= 0.02f && vp.y <= 0.98f;
            if (!inViewport)
            {
                slot.visibleAccum = 0f;
                continue;
            }

            slot.visibleAccum += 0.5f;
            if (slot.visibleAccum >= 1.0f && slot.impressionCooldown <= 0f)
            {
                BillboardCampaign active = campaigns[slot.activeCampaignListIndex];
                active.impressions++;
                active.viewSeconds += slot.visibleAccum;
                PlayerPrefs.SetInt("AbujaAds_Imp_" + active.id, active.impressions);
                PlayerPrefs.SetFloat("AbujaAds_Sec_" + active.id, active.viewSeconds);
                slot.visibleAccum = 0f;
                slot.impressionCooldown = 10f;
            }
        }
    }

    public string GetFeaturedSpotsSummary()
    {
        if (campaigns.Count == 0)
            return "No active Abuja sponsors configured.";

        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < campaigns.Count; i++)
        {
            if (i > 0) sb.Append("  •  ");
            sb.Append($"{campaigns[i].businessName} ({campaigns[i].impressions} views)");
        }
        return sb.ToString();
    }

    public void FlushAnalyticsIfConfigured()
    {
        PlayerPrefs.Save();
        if (string.IsNullOrEmpty(analyticsEndpoint))
            return;
        if (!analyticsEndpoint.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !analyticsEndpoint.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return;

        CampaignImpressionRecord[] recs = new CampaignImpressionRecord[campaigns.Count];
        for (int i = 0; i < campaigns.Count; i++)
        {
            recs[i] = new CampaignImpressionRecord
            {
                id = campaigns[i].id,
                businessName = campaigns[i].businessName,
                impressions = campaigns[i].impressions,
                viewSeconds = campaigns[i].viewSeconds
            };
        }

        CampaignAnalyticsPayload payload = new CampaignAnalyticsPayload
        {
            packageId = Application.identifier,
            appVersion = Application.version,
            records = recs
        };

        StartCoroutine(PostAnalyticsJson(analyticsEndpoint, JsonUtility.ToJson(payload)));
    }

    IEnumerator FetchRemoteManifestAndAds(string url)
    {
        using (UnityWebRequest req = UnityWebRequest.Get(url))
        {
            req.timeout = 10;
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success || string.IsNullOrEmpty(req.downloadHandler.text))
                yield break;

            BillboardManifest remote = null;
            try
            {
                remote = JsonUtility.FromJson<BillboardManifest>(req.downloadHandler.text);
            }
            catch (Exception)
            {
                yield break;
            }

            if (remote == null || remote.campaigns == null || remote.campaigns.Length == 0)
                yield break;

            if (!string.IsNullOrEmpty(remote.analyticsEndpoint))
                analyticsEndpoint = remote.analyticsEndpoint;

            List<BillboardCampaign> updated = new List<BillboardCampaign>();
            for (int i = 0; i < remote.campaigns.Length; i++)
            {
                BillboardCampaign rc = remote.campaigns[i];
                if (rc == null || string.IsNullOrEmpty(rc.id))
                    continue;

                InitializeCampaignRuntime(rc);
                updated.Add(rc);

                if (!string.IsNullOrEmpty(rc.imageUrl) &&
                    (rc.imageUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                     rc.imageUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
                {
                    yield return StartCoroutine(DownloadAndCacheCampaignTexture(rc));
                }
            }

            if (updated.Count > 0)
            {
                campaigns.Clear();
                campaigns.AddRange(updated);
                RefreshAllRegisteredBillboards();
            }
        }
    }

    IEnumerator DownloadAndCacheCampaignTexture(BillboardCampaign campaign)
    {
        using (UnityWebRequest req = UnityWebRequest.Get(campaign.imageUrl))
        {
            req.timeout = 15;
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
                yield break;

            byte[] data = req.downloadHandler.data;
            if (data == null || data.Length < 16)
                yield break;

            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!tex.LoadImage(data))
            {
                Destroy(tex);
                yield break;
            }

            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;
            campaign.texture = tex;

            try
            {
                string cacheFile = GetCacheFilePath(campaign.id);
                string dir = Path.GetDirectoryName(cacheFile);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllBytes(cacheFile, data);
            }
            catch (Exception)
            {
            }

            RefreshAllRegisteredBillboards();
        }
    }

    IEnumerator PostAnalyticsJson(string endpoint, string json)
    {
        byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
        using (UnityWebRequest req = new UnityWebRequest(endpoint, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(bodyRaw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = 8;
            yield return req.SendWebRequest();
        }
    }
}
