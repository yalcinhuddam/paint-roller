using UnityEngine;
public class moveObject : MonoBehaviour
{
    public enum axis { X, Z }
    public axis moveAxis;
    public GameObject startPos, EndPos;
    public float moveSpeed, DistanceToMove;
    Vector3 center, offset;
    void Start()
    {
        center = transform.position;
        offset = (moveAxis == axis.X ? Vector3.right : Vector3.forward) * DistanceToMove;
    }

    void Update()
    {
        Vector3 target = center + offset;
        transform.position = Vector3.MoveTowards(transform.position, target, moveSpeed * Time.deltaTime);
        if (Vector3.Distance(transform.position, target) < .01f) offset = -offset;
    }
}
