using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class levelloader : MonoBehaviour
{
    public int levelNo;
    public Slider slider;

    IEnumerator Start()
    {
        levelNo = PlayerPrefs.GetInt("level", 1);
        var operation = SceneManager.LoadSceneAsync("LevelLoader");
        while (!operation.isDone)
        {
            if (slider) slider.normalizedValue = Mathf.Clamp01(operation.progress / .9f);
            yield return null;
        }
    }
}
