using System.Collections.Generic;
using BoingKit;
using UnityEngine;

public class LevelSpawner : MonoBehaviour
{
    public List<GameObject> levels;
    public BoingReactorField reactor;
    public const int LastLevel = 112;
    public const int MissingLevel = 69;
    GameObject current;
    int levelName;

    void Start() => LoadLevel(PlayerPrefs.GetInt("scene", 1));
    public void retryMethod() => LoadLevel(levelName);

    public void NextLevel()
    {
        LoadLevel(levelName + 1);
        PlayerPrefs.SetInt("scene", levelName);
        PlayerPrefs.Save();
    }

    public void LoadLevel(int number)
    {
        // The supplied build skips Level69 and includes Level112.
        if (number > LastLevel) number = Random.Range(10, LastLevel + 1);
        number = Mathf.Max(number, 1);
        if (number == MissingLevel) number++;
        var prefab = Resources.Load<GameObject>("levels/Level" + number);
        if (!prefab) throw new System.InvalidOperationException("Missing level " + number);
        if (current)
        {
            current.SetActive(false);
            Destroy(current);
        }
        levelName = number;
        current = Instantiate(prefab, prefab.transform.position, prefab.transform.rotation);
        GameManager.Instance.BeginLevel(current, reactor);
    }
}
