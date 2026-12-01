using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using NUnit.Framework.Constraints;
using NUnit.Framework.Interfaces;
using TMPro;
public enum TurnStep
{
    ChooseSkill,
    ChooseTarget,
    MoveAction,
    ChooseSwapTarget,
    SkipTurn,
    ExecutingSkill,
    Finish
}

public class BattleManager : MonoBehaviour
{
    
    public BattleHud hud;
    public BattlePresentation presentation;
    public CameraController camera_controller;

    [SerializeField] List<BattleChar> initiative = new List<BattleChar>();
    [SerializeField] GameObject pj_prefab, enemy_prefab, tomb_prefab;

    [SerializeField] List<BattleCharSO> pjs, enemy;

    [SerializeField] BattleChar[] pj_slot = new BattleChar[4];
    [SerializeField] BattleChar[] enemy_slot = new BattleChar[4];
    [SerializeField] List<BattleChar> test = new List<BattleChar>();

    public BattleChar current { get; private set; }

    public int turn { get; private set; } = 1;
    public int wave { get; private set; } = 1;
    [SerializeField] TMP_Text turn_text, wave_text;

    [SerializeField] int initiative_index = 0;
    private void Awake()
    {
        
    }

    void Start()
    {
        List<PJData> pjs_data = new();
        List<EnemyData> enemy_data = new();    

        foreach(BattleCharSO p in pjs) { pjs_data.Add(new PJData(p as PJSO)); }
        foreach(BattleCharSO n in enemy) { enemy_data.Add(new EnemyData(n as EnemySO)); }
        StartBattle(pjs_data, enemy_data);
    }

    // Update is called once per frame
    void Update()
    {

    }

    public void StartBattle(List<PJData> pjs, List<EnemyData> enemies)
    {
        initiative_index = 0;
        SpawnCharacters(pjs, enemies);
        hud.SetCharacters(pj_slot[0], enemy_slot[0]);   
        hud.lifeManager.SpawnBars(initiative);
        StartCoroutine(TurnOrder());
        UpdateRoundText();
    }
    
    public void EndBattle()
    {
        hud.lifeManager.DeleteBars();
        UpdateRoundText();
    }

    IEnumerator TurnOrder()
    {
        while (true)
        {
            StartTurn();
            yield return new WaitForSeconds(.5f);
            yield return StartCoroutine(current.OnGoingTurn());
            EndTurn();
            yield return StartCoroutine(SyncVisualPositions());
        }
    }

    void StartTurn()
    {
        CheckCharactersAlive();
        SetCurrent(initiative_index);
        hud.OnStartTurn(current);
        current.SetRound();
        RefreshHUD();
        UpdateRoundText();
    }

    void EndTurn()
    {
        current.OnEndTurn();
        hud.UnsubscribeEvents(current);
        initiative_index++;
        if (initiative_index > initiative.Count - 1) { initiative_index = 0; turn++; }
        
        RefreshHUD();
        camera_controller.SetEndRoundAxis();
    }

    void SetCurrent(int i)
    {
        if (i >= initiative.Count)
        {
            current = initiative[0];
            initiative_index = 0;
            return;
        }
        current = initiative[i];    
    }


    void SpawnCharacters(List<PJData> pjs, List<EnemyData> enemies)
    {
        for (int i = 0; i < pjs.Count; i++)
        {
            GameObject pj = Instantiate(pj_prefab);
            PjController ctrl = pj.GetComponent<PjController>();
            InitiateCharacter(ctrl, pjs[i]);
            PlaceCharacters(ctrl);
        }

        for(int i = 0; i < enemies.Count; i++)
        {
            GameObject n = Instantiate(enemy_prefab);
            EnemyController ctrl = n.GetComponent<EnemyController>();
            InitiateCharacter(ctrl, enemies[i]);
            PlaceCharacters(ctrl);
        }

        SetInitiative();
        SetCharacterSpriteRender();
        SetContext();
        SetAllPosition();
        SetStatusBar();
    }

    void SetStatusBar()
    {
        hud.statusBarManager.ClearBar();
        foreach (BattleChar b in initiative)
        {
            hud.statusBarManager.CreateStatusBar(b);
        }
    }

    public void CheckCharactersAlive()
    {
        List<BattleChar> all_chars = new List<BattleChar>();
        List<BattleChar> death_chars = new List<BattleChar>();
        for(int i = 0; i < 4; i++)
        {
            if (pj_slot[i] != null) all_chars.Add(pj_slot[i]);
            if (enemy_slot[i] != null) all_chars.Add(enemy_slot[i]);
        }

        foreach(BattleChar ch in all_chars)
        {
            if (ch.CheckAlive()) continue;
            StartCoroutine(CharacterDeath(ch));
        }
    }

    public void RefreshHUD()
    {
        hud.RefreshHUD();
    }

    void SetCharacterSpriteRender()
    {
        for (int i = 0; i < pj_slot.Length; i++) 
        {
            if (pj_slot[i] == null) continue;
            BattleChar pj = pj_slot[i];
            pj.sprite_renderer.sortingOrder = 100 + (-1 * i); 
            pj.sprite_renderer.flipX = pj is BattleTomb ? true : false;
        }

        for (int i = 0; i < enemy_slot.Length; i++)
        {
            if (enemy_slot[i] == null) continue;
            BattleChar n = enemy_slot[i];
            n.sprite_renderer.sortingOrder = 100 + (-1 * i);
            n.sprite_renderer.flipX = n is BattleTomb ? false : true;
        }
    }

    public void PlaceCharacters(BattleChar character)
    {
        if (character is EnemyController)
        {
            for (int i = 0; i < enemy_slot.Length; i++)
            {
                if (CheckOccupyPos(enemy_slot, i)) continue;

                enemy_slot[i] = character;
                break;
            }
            return;
        }
        for (int i = 0; i < pj_slot.Length; i++)
        {
            if (CheckOccupyPos(pj_slot, i)) continue;

            pj_slot[i] = character;
            break;
        }
    }

    public bool CheckOccupyPos(BattleChar[] list, int pos)
    {
        return list[pos] != null;
    }

    void SetInitiative()
    {
        initiative = initiative.OrderByDescending(a => a.GetStat(StatType.SPD)).ToList();   
    }

    void SetContext()
    {
        List<BattleChar> off = new List<BattleChar>();
        for(int i = 0; i < pj_slot.Length; i++)
        {
            if (pj_slot[i] != null)
            {
                if (off.Contains(pj_slot[i])) continue;
                pj_slot[i].CreateContext(pj_slot.Where(b => b != null).ToList(), enemy_slot.Where(b => b != null).ToList(), i);
                off.Add(pj_slot[i]);
            }
        }
        for (int i = 0; i < enemy_slot.Length; i++)
        {
            if (enemy_slot[i] != null)
            {
                if (off.Contains(enemy_slot[i])) continue;
                enemy_slot[i].CreateContext(enemy_slot.Where(b => b != null).ToList(), pj_slot.Where(b => b != null).ToList(), i);
                off.Add(pj_slot[i]);
            }
        }
    }

    void SetAllPosition()
    {
        List<BattleChar> off = new List<BattleChar>();
        for (int i = 0; i < pj_slot.Length; i++)
        {
            if (off.Contains(pj_slot[i])) continue;
            if(pj_slot[i] != null) { pj_slot[i].transform.position = GetWorldPos(i, pj_slot[i]); }
            off.Add(pj_slot[i]);
        }
        for(int i = 0; i < enemy_slot.Length; i++)
        {
            if (off.Contains(enemy_slot[i])) continue;
            if (enemy_slot[i] != null) { enemy_slot[i].transform.position = GetWorldPos(i, enemy_slot[i]); }
            off.Add(enemy_slot[i]);
        }
    }

    Vector3 GetWorldPos(int i, BattleChar c)
    {
        BattleChar[] battleChar = enemy_slot.Where(b => b == c).ToArray();
        if (battleChar.Length > 0)
        {
            return (Vector3)(i * 2.5f * Vector2.right)
                + new Vector3(3, -1.25f, -8f);
        }

        return (Vector3)(i * 2.5f * Vector2.left)
            + new Vector3(-3, -1.25f, -8f);
    }

    void InitiateCharacter(BattleChar b, BattleCharData data)
    {
        initiative.Add(b);
        b.SetBattleChar(data);
        b.SetBattleManager(this);
        b.InitStats();
    }

    IEnumerator SyncVisualPositions()
    {
        List<Coroutine> movements = new List<Coroutine>();
        for (int i = 0; i < pj_slot.Length; i++)
        {
            if (pj_slot[i] != null)
            {
                Vector2 targetPos = GetWorldPos(i, pj_slot[i]);
                movements.Add(StartCoroutine(MoveToPosition(pj_slot[i].transform, targetPos)));
            }
        }

        for (int i = 0; i < enemy_slot.Length; i++)
        {
            if (enemy_slot[i] != null)
            {
                Vector2 targetPos = GetWorldPos(i, enemy_slot[i]);
                movements.Add(StartCoroutine(MoveToPosition(enemy_slot[i].transform, targetPos)));
            }
        }

        foreach (var move in movements)
        {
            yield return move;
        }
    }

    IEnumerator MoveToPosition(Transform tf, Vector3 target)
    {
        Vector3 start = tf.position;
        float duration = 0.4f;
        float time = 0f;

        while (time < duration)
        {
            time += Time.deltaTime;

            float t = time / duration;
            t = Mathf.SmoothStep(0f, 1f, t);

            tf.position = Vector3.Lerp(start, target, t);
            hud.lifeManager.MoveBars();
            hud.statusBarManager.UpdatePos();
            yield return null;
        }

        tf.position = target;
        hud.statusBarManager.UpdatePos();
    }


    public void SwapPosition(BattleChar c, int pos)
    {
        if (c == null ) { return;}
        Debug.Log($"{c.name} se moveu");
        if(c is PjController)
        {
            List<BattleChar> pj = pj_slot.Where(x => x != c).ToList();
            pj.Insert(pos, c);
            pj_slot = pj.ToArray();
        }

        if(c is EnemyController)
        {
            List<BattleChar> n = enemy_slot.Where(x => x != c).ToList();
            n.Insert(pos, c);
            enemy_slot = n.ToArray();
        }
        SetCharacterSpriteRender();
        SetContext();
    }

    public void InitiativeRemove(BattleChar b)
    {
        if (initiative.Contains(b)) { initiative.Remove(b); }
    }

    public void SlotRemove(BattleChar b)
    {
        for(int i = 0; i < 4; i++)
        {
            if(pj_slot[i] == b) pj_slot[i] = null;
            if(enemy_slot[i] == b) enemy_slot[i] = null;
        }
    }

    public void HudRemoveCharInfo(BattleChar c)
    {
        hud.lifeManager.IndividualDelete(c);
        hud.statusBarManager.DeleteBar(c);
    }

    public int GetPosition(BattleChar b)
    {
        for (int i = 0; i < pj_slot.Length; i++)
        {
            if (pj_slot[i] == b)
                return i;
        }

        for (int i = 0; i < enemy_slot.Length; i++)
        {
            if (enemy_slot[i] == b)
                return i;
        }

        return -1;
    }

    IEnumerator CharacterDeath(BattleChar b)
    {
        InitiativeRemove(b);
        SlotRemove(b);
        HudRemoveCharInfo(b);
        if(b is not BattleObjects) { SpawnTomb(b); }
        SetContext();
        SetAllPosition();
        b.CharacterDeath();
        hud.lifeManager.MoveBars();
        yield return null;
    }

    void SpawnTomb(BattleChar b)
    {
        GameObject tomb = Instantiate(tomb_prefab);
        BattleTomb battleTomb = tomb.GetComponent<BattleTomb>();
        hud.lifeManager.IndividualSpawn(battleTomb);
        hud.statusBarManager.CreateStatusBar(battleTomb);
        if (b is EnemyController)
        {
            enemy_slot[b.GetSelfPos()] = battleTomb;
            return;
        }

        pj_slot[b.GetSelfPos()] = battleTomb;
    }

    void UpdateRoundText() 
    {
        wave_text.text = $"{wave}";
        turn_text.text = $"Rodada: {turn}";
    }   
}
