using UnityEngine;
using System.Collections.Generic;
using BoingKit;

// The shipped levels have their grids baked into the hierarchy.
public class spawnObjects : MonoBehaviour
{
    public enum spawnMethod { Double, Single }
    public GameObject itemsToSpawn, cube;
    public List<Vector3> grids;
    public float gridSpacingOffset;
    public BoingReactorField boingEffect;
    public Color bushColor;
    public spawnMethod SpawnObj;
    public bool spawnObj;
    public Transform bushParent;
}
