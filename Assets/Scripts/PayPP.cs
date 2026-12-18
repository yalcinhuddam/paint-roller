using UnityEngine;

public class PayPP : MonoBehaviour
{
    public bool once, COLLECTED;
    void OnTriggerEnter(Collider other)
    {
        if (once || !other.CompareTag("Player")) return;
        if (!COLLECTED) gameObject.SetActive(false);
        once = COLLECTED = true;
    }
}
