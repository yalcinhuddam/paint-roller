using UnityEngine;
using BoingKit;

public class MakeHole : MonoBehaviour
{
    void OnCollisionEnter(Collision hit) => OnTriggerEnter(hit.collider);
    void OnTriggerEnter(Collider hit)
    {
        if (hit.CompareTag("Player") || !hit.TryGetComponent(out BoingReactorFieldCPUSampler tile)) return;
        var game = GameManager.Instance;
        if (game) game.totalCount--;
        tile.tag = "Player";
        Destroy(tile.transform.parent.gameObject);
    }
}
