using System.Collections.Generic;
using BoingKit;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;
    public Transform bushParent;
    public Color ParticleColor;
    public float totalCount, collected;
    public GameObject player;
    public ParticleSystem[] colorEffect;
    public bool gameOver;
    public List<GameObject> _BGs;
    public int count;
    public List<Color> startColor, platColor, lastColor, fogColor;
    public Material[] playerMat;
    public int selectedNo;
    public BoingReactorField reactTransform;
    public ParticleSystem popEffect;
    Material paint;
    public bool Failed { get; private set; }

    void Awake() => Instance = this;
    void OnDestroy() { if (paint) Destroy(paint); }

    public void BeginLevel(GameObject root, BoingReactorField reactor)
    {
        selectedNo = Random.Range(0, startColor.Count);
        player = root.GetComponentInChildren<RotateScript>().gameObject;
        bushParent = root.GetComponentInChildren<spawnObjects>().bushParent;
        reactTransform = root.GetComponentInChildren<BoingReactorField>();
        if (reactor && reactTransform)
            reactor.transform.SetPositionAndRotation(reactTransform.transform.position, reactTransform.transform.rotation);
        totalCount = root.GetComponentsInChildren<BoingReactorFieldCPUSampler>().Length;
        count = 0;
        collected = 0;
        gameOver = Failed = false;
        RenderSettings.fog = true;
        RenderSettings.fogColor = fogColor[selectedNo];
        ParticleColor = lastColor[selectedNo];
        if (paint) Destroy(paint);
        paint = null;
        for (int i = 0; i < _BGs.Count; ++i) _BGs[i].SetActive(i == selectedNo);
        CanvasManager.Instance.ResetPanels(ParticleColor);
        SilenceMusic();
    }

    static void SilenceMusic()
    {
        if (Audiomanager.Instance && Audiomanager.Instance.AudioClip)
            Audiomanager.Instance.AudioClip.volume = 0;
    }

    public void ColorMethod(Collider other)
    {
        if (gameOver || Failed || !other.TryGetComponent(out BoingReactorFieldCPUSampler tile)
            || tile.CompareTag("Player")) return;
        tile.tag = "Player";
        var mesh = tile.GetComponentInChildren<MeshRenderer>();
        if (mesh)
        {
            if (!paint) paint = new Material(mesh.sharedMaterial) { color = ParticleColor };
            mesh.sharedMaterial = paint;
            tile.Bend(player.transform.position, .4f, 27f);
        }
        if (colorEffect.Length > 0)
        {
            var fx = colorEffect[count];
            count = (count + 1) % colorEffect.Length;
            fx.transform.position = other.transform.position;
            var main = fx.main;
            main.startColor = ParticleColor;
            fx.Play();
            if (fx.TryGetComponent(out AudioSource sound)) sound.Play();
        }

        collected++;
        CanvasManager.Instance.filler.fillAmount = collected / totalCount;
        if (collected < totalCount) return;
        gameOver = true;
        CanvasManager.Instance.LevelWinPanel.SetActive(true);
        if (popEffect) popEffect.Play();
        SilenceMusic();
    }

    public void Fail()
    {
        if (gameOver || Failed) return;
        Failed = true;
        CanvasManager.Instance.LevelFailPanel.SetActive(true);
        SilenceMusic();
    }
}
