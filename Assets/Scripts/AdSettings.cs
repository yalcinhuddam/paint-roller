using UnityEngine;

public class AdSettings : ScriptableObject
{
    [System.Serializable]
    public class PlatformSettings
    {
        public string appId, placementId, rewardedPlacementId;
        public float adTimeInterval;
        public bool isAutoAdLoad;
    }
    public PlatformSettings vungleSettings;
}
