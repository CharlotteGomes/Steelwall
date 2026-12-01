using UnityEngine;

public class LifeBar : MonoBehaviour
{
    public BattleChar character { get; private set; }
    [SerializeField] LifeBarFill fill;
    [SerializeField] BackLifeBar backFill;
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
    }

    public void SetCharacter(BattleChar character)
    {
        this.character = character;
        UpdateBars();
        SetPos();
        SetSize();
    }

    public void UpdateBars()
    {
        fill.UpdateBar(character);
        StartCoroutine(backFill.UpdateBar(character));
    }

    public void SetPos()
    {
        transform.position = character.transform.position + new Vector3(0, -.25f, 0f);
    }

    public void SetSize()
    {
        transform.localScale = Vector2.one;
    }

    public void HideLifeBar()
    {
        if (gameObject.activeSelf == false) return;
        gameObject.SetActive(false);
    }

    public void ShowLifeBar()
    {
        if (gameObject.activeSelf == true) return; 
        gameObject.SetActive(true);
    }
}
