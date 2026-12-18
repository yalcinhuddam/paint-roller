using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

public class CanvasManager : MonoBehaviour, IPointerDownHandler
{
    public static CanvasManager Instance;
    public Image filler;
    public GameObject LevelWinPanel, LevelFailPanel;
    public TextMeshProUGUI leveltext;
    public LevelSpawner spawner;
    int levelShowNo;
    int lastTapFrame = -1;

    // GamePanel covers the play area. Buttons consume pointer-down before it reaches the canvas.
    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || lastTapFrame == Time.frameCount)
            return;
        var game = GameManager.Instance;
        if (!game || !game.player || game.gameOver || game.Failed) return;
        lastTapFrame = Time.frameCount;
        game.player.GetComponent<RotateScript>().SwitchPivot();
    }

    void Awake()
    {
        Instance = this;
        levelShowNo = Mathf.Max(1, PlayerPrefs.GetInt("levelshow", 1));
    }

    public void ResetPanels(Color color)
    {
        LevelWinPanel.SetActive(false);
        LevelFailPanel.SetActive(false);
        filler.fillAmount = 0;
        filler.color = color;
        leveltext.text = "Level " + levelShowNo;
    }

    public void nextlevel()
    {
        PlayerPrefs.SetInt("levelshow", ++levelShowNo);
        PlayerPrefs.SetInt("levelspawn", PlayerPrefs.GetInt("levelspawn") + 1);
        spawner.NextLevel();
    }

    public void retryMethod() => spawner.retryMethod();
    public void ExitGame() => Application.Quit();
}
