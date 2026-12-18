using UnityEngine;

public class RotateScript : MonoBehaviour
{
    public Transform Top, Bottom, Child;
    public float rotSpeed;
    public bool start;
    public LayerMask layer;
    public GameObject[] bubbleEffect;
    public MeshRenderer[] playerColors;
    public ParticleSystem popeffects;
    Transform pivot, ray;

    void Awake()
    {
        pivot = Top;
        ray = Child.GetChild(0);
    }

    void Start()
    {
        var game = GameManager.Instance;
        foreach (var mesh in playerColors) mesh.sharedMaterial = game.playerMat[game.selectedNo];
    }

    void Update()
    {
        pivot.Rotate(0, rotSpeed * 90f * Time.deltaTime, 0, Space.Self);
    }

    public void SwitchPivot()
    {
        var game = GameManager.Instance;
        if (game.gameOver || game.Failed) return;
        start = true;
        if (!Physics.Raycast(ray.position, Vector3.down, out RaycastHit ground, 10f, layer))
        {
            rotSpeed = 0;
            foreach (var body in GetComponentsInChildren<Rigidbody>())
            {
                body.isKinematic = false;
                body.useGravity = true;
            }
            foreach (var effect in bubbleEffect) effect.SetActive(true);
            game.Fail();
            return;
        }

        // Keep the pivot fixed to the platform even on moving levels.
        transform.SetParent(ground.transform.parent.parent, true);
        var next = pivot == Top ? Bottom : Top;
        // Preserve the roller's world pose while moving Cinemachine's follow target to the new pivot.
        next.SetParent(null, true);
        Child.SetParent(next, true);
        pivot.SetParent(next, true);
        transform.position = next.position;
        next.SetParent(transform, true);
        pivot = next;
        ray = Child.GetChild(pivot == Bottom ? 1 : 0);
        rotSpeed = -rotSpeed;
    }

    void OnTriggerEnter(Collider other)
    {
        if (start && !other.CompareTag("Player")) GameManager.Instance.ColorMethod(other);
    }

    // A tile may already overlap the roller when the first tap enables painting.
    void OnTriggerStay(Collider other) => OnTriggerEnter(other);
}
