using UnityEngine;

public class Lasteffect : MonoBehaviour
{
    public Transform movepos;
    public float speed;
    void Update()
    {
        if (movepos) transform.position = Vector3.MoveTowards(transform.position, movepos.position, speed * Time.deltaTime);
    }
}
