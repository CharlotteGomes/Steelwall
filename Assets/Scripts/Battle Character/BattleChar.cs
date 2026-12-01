using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;



public enum StatType
{
    SPD,
    DMG_MIN,
    DMG_MAX,
    CRIT,
    PROTECT,
    DODGE,
    ACCURACY,
    LIFE_MAX,
    LIFE_CURRENT,
    MOVE,
    R_STUN,
    R_MOVE,
    R_DEBUFF,
    R_BLEED,
    R_POISON,
    R_SANITY,
    NOONE,
}

public abstract class BattleChar : MonoBehaviour, IPointerClickHandler
{
    public Transform tf { get ; private set; }
    public SpriteRenderer sprite_renderer { get; private set; }

    [Header("BattleInfo")]
    public bool its_alive_form = true;
    [SerializeField] protected int life_max;
    [SerializeField] protected int life_current;
    [SerializeField] protected int protect, dodge, damage_min, damage_max, accuracy, spd, crit, move;
    public List<StatusResistence> Resistences = new List<StatusResistence>();
    [SerializeField] protected BattleCharData battle_char;
    [SerializeField] protected BattleContext ctx;
    [SerializeField] protected List<FavoritePos> favorite_pos = new();

    public CharacterSpriteSO spriteSO { get; private set; }

    [SerializeField] protected List<StatusEffectData> StatusEffect = new();
    [SerializeField] protected List<StatsModifierSO> StatsModifier = new();
    // Modificadores percentuais aplicados durante a batalha.
    private Dictionary<StatType, float> runtimeStatMultipliers = new();

    public IReadOnlyList<StatusEffectData> status_effects => StatusEffect.AsReadOnly();
    
    public BattleContext Context => ctx;
    [SerializeField] protected SkillSO skill_current;
    [SerializeField] protected SkillData skill_current_data;
    [SerializeField] protected TurnStep step;
    protected BattleManager battle_manager;

    [Header("Actions")]
    public Action<BattleChar> OnStartMyTurn;

    public Action<SkillSO> OnSkillSelect;
    public Action<SkillData> OnSkillConfirm;
    public Action OnSkillCancel;

    public Action<List<BattleChar>> OnBattleCharSelect;

    public Action OnMoveActionSelect;
    public Action<BattleContext> OnMoveConfirm;
    public Action OnMoveCancel;
    public Action<BattleChar> OnSwapTargetSelect;

    public Action OnSkipSelect;

    public Action OnEndMyTurn;

    public Action<BattleChar> OnDeath;

    #region Init
    public virtual void InitStats()
    {
        name = battle_char.Name;
        spriteSO = battle_char.sprites;
        life_max = battle_char.life;
        life_current = life_max;
        protect = battle_char.protect;
        dodge = battle_char.dodge;
        damage_min = battle_char.damage_min;
        damage_max = battle_char.damage_max;
        accuracy = battle_char.accuracy;
        spd = battle_char.spd;
        crit = battle_char.crit;
        move = battle_char.move_range;
        sprite_renderer.sprite = spriteSO.idle;
        runtimeStatMultipliers.Clear();
        Resistences.Add(new StatusResistence(ResistenceType.STUN, battle_char.stun));
        Resistences.Add(new StatusResistence(ResistenceType.DEBUFF, battle_char.debuff));
        Resistences.Add(new StatusResistence(ResistenceType.BLEED, battle_char.bleed));
        Resistences.Add(new StatusResistence(ResistenceType.POISON, battle_char.poison));
        Resistences.Add(new StatusResistence(ResistenceType.MOVE, battle_char.move));
        Resistences.Add(new StatusResistence(ResistenceType.SANITY, battle_char.sanity));
    }

    public virtual void SetFavoritePos(List<SkillSO> so_list)
    {
        favorite_pos.Clear();
        for(int ii = 0;  ii < 4; ii++)
        {
            favorite_pos.Add(new FavoritePos());
        }

        foreach (SkillSO so in so_list)
        {
            for(int i = 0; i < so.use_pos.Length; i++)
            {
                favorite_pos[so.use_pos[i]].AddSkill(so);
            }
        }
    }

    public void SetBattleChar(BattleCharData battle_char)
    {
        this.battle_char = battle_char;
    }

    public void ModifyStat(StatType stat, float percentage)
    {
        // Não modificamos a vida atual nem o tipo vazio.
        if (stat == StatType.LIFE_CURRENT || stat == StatType.NOONE)
            return;

        if (!runtimeStatMultipliers.ContainsKey(stat))
            runtimeStatMultipliers[stat] = 1f;

        // Acumula o bônus multiplicativamente.
        runtimeStatMultipliers[stat] *= 1f + percentage;
    }

    public void SetBattleManager(BattleManager battle)
    {
        battle_manager = battle;
    }
    public void CreateContext(List<BattleChar> allies, List<BattleChar> enemies, int pos)
    {
        if (ctx == null) ctx = new BattleContext();
        ctx.Self = this;
        ctx.Party = allies;
        ctx.Enemies = enemies;
        ctx.SelfPosition = pos;
    }

    #endregion

    #region Generic
    public void TakeDamage(DamageInfo info)
    {
        Debug.Log($"dano pré defesa: {info.value}");
        if(!info.ignore_prot) ReduceDamage(info);
        Debug.Log($"dano pós defese: {info.value}");
        OnDamageTaken(info);
        if(info.value >= 0)
        {
            life_current = (int)Mathf.Clamp(GetStat(StatType.LIFE_CURRENT) - info.value, 0, Mathf.Infinity);
        }
    }

    public void DealDamage(DamageInfo info)
    {
        OnDamageDealt(info);   
        if(info.value >= 0)
        {
            info.target.TakeDamage(info);
        }
    }

    public void ReduceDamage(DamageInfo info)
    {
        if (info.value >= 0)
        {
            float prot = GetStat(StatType.PROTECT);
            Debug.Log(info.value * prot / 100);
            info.value -= (int)(info.value * (prot / 100));
        }
    }

    public void ReceiveHeal(HealInfo info)
    {
        Debug.Log($"ME CURARAM EM {info.value}");
        OnHealReceived(info);
        if(info.value >= 0)
        {
            life_current = (int)Mathf.Clamp(GetStat(StatType.LIFE_CURRENT) + info.value, 0, GetStat(StatType.LIFE_MAX));
        }
    }

    public void DealHeal(HealInfo info)
    {
        OnHealGiven(info);
        if(info.value >= 0)
        {
            info.target.ReceiveHeal(info);
        }
    }

    public void GiveStatus(StatusEffectData data)
    {
        OnGiveStatus(data);
        data.owner.ReceiveStatus(data);
    }

    public void ReceiveStatus(StatusEffectData data)
    {
        Debug.Log(data.effectName);
        OnReceiveStatus(data);
        if (data.resistiable == true) {
            foreach (StatusResistence st in Resistences)
            {
                if (st.resist == data.sfSO.type)
                {
                    int roll = UnityEngine.Random.Range(0, 101);
                    if (roll < st.value) {return; }
                }
            } 
        }
        if(data.stacks == 0) { data.OnApply(); return; }
        foreach (var s in StatusEffect)
        {
            if (data.effectName == s.effectName) { s.OnStackPile(data); return; }
        }
        StatusEffect.Add(data);
        data.OnApply();
    }

    public void StatusRemove(StatusEffectData status)
    {
        if (StatusEffect.Contains(status))
        {
            StatusEffect.Remove(status);
            status.OnRemove();
        }
        OnStatusRemoved(status);
    }

    public bool CheckAlive()
    {
        return life_current <= 0 ? false : true;
    }

    public void CharacterDeath()
    {
        OnCharacterDeath();
        OnDeath?.Invoke(this);
        Destroy(gameObject);
    }
    public void ReceiveStatsModifier(StatsModifierSO modifier)
    {
        if(modifier != null)
        {
            StatsModifier.Add(modifier);
        }
    }

    public void RemoveStatsModifier(StatsModifierSO modifier)
    {
        if (StatsModifier.Contains(modifier))
        {
            StatsModifier.Remove(modifier);
        }
    }

    public int GetStatsModifier(StatType t)
    {
        List<StatsModifierSO> flat = StatsModifier.FindAll(x => x.flat == true && x.statType == t).ToList();
        List<StatsModifierSO> percent = StatsModifier.FindAll(x => x.flat == false && x.statType == t).ToList();

        int value = 0;
        foreach (StatsModifierSO modifier in flat)
        {
            value += modifier.value;
        }
        foreach(StatsModifierSO modifier in percent)
        {
            value += (int)(GetBaseStat(modifier.statType) * (modifier.value / 100f));
        }
        return value;   
    }
    #endregion

    #region Turn Events
    public void OnStartTurn()
    {
        foreach(StatusEffectData status in StatusEffect)
        {
            status.OnStartTurn();
        }
        CheckStatusEffect();
    }

    public void OnEndTurn()
    {
        foreach (StatusEffectData status in StatusEffect)
        {
            status.OnEndTurn();
        }
        CheckStatusEffect();
    }

    public void OnUseSkill(BattleResult result)
    {
        foreach (StatusEffectData status in StatusEffect)
        {
            status.OnUseSkill(result);
        }
        CheckStatusEffect();
    }
    public void OnDamageDealt(DamageInfo info)
    {
        foreach (StatusEffectData status in StatusEffect)
        {
            status.OnDamageDealt(info);
        }
        CheckStatusEffect();
    }

    public void OnDamageTaken(DamageInfo info)
    {
        foreach (StatusEffectData status in StatusEffect)
        {
            status.OnDamageTaken(info);
        }
        CheckStatusEffect();
    }

    public void OnHealGiven(HealInfo info)
    {
        foreach(StatusEffectData status in StatusEffect)
        {
            status.OnHealGiven(info);
        }
        CheckStatusEffect();
    }
    public void OnHealReceived(HealInfo info) 
    {
        foreach(StatusEffectData status in StatusEffect)
        {
            status.OnHealReceived(info);
        }
        CheckStatusEffect();
    }
    public void OnReceiveStatus(StatusEffectData status)
    {
        foreach(StatusEffectData s in StatusEffect)
        {
            s.OnReceiveStatus(status);
        }
        CheckStatusEffect();
    }

    public void OnGiveStatus(StatusEffectData status)
    {
        foreach(StatusEffectData s in StatusEffect)
        {
            s.OnGiveStatus(status);
        }
        CheckStatusEffect();
    }   

    public void OnStatusRemoved(StatusEffectData status)
    {
        foreach(StatusEffectData s in StatusEffect)
        {
            s.OnStatusRemoved(status);
        }
        CheckStatusEffect();
    }

    public void OnCharacterDeath() {
        foreach(StatusEffectData status in StatusEffect)
        {
            status.OnCharacterDeath();
        }
        CheckStatusEffect();
    }

    public void CheckStatusEffect()
    {
        List<StatusEffectData> s = StatusEffect.ToList();
        foreach (StatusEffectData status in s)
        {
            if(status.stacks <= 0) {StatusRemove(status); }
        }
    }
    #endregion

    #region Skill functions
    public virtual IEnumerator StartSkill()
    {
        BattleResult result = new BattleResult();
        result.attacker = this;
        result.skill = skill_current;
        yield return StartCoroutine(OnGoingSkill(result));
    }

    public virtual IEnumerator OnGoingSkill(BattleResult result) 
    {
        ResolveSkill(result);
        yield return StartCoroutine(FinishingSkill(result));
    }

    public virtual IEnumerator FinishingSkill(BattleResult result)
    {
        skill_current_data.Execute(this, result);
        yield return null;
        battle_manager.hud.OnPresentationStart(result);
        yield return StartCoroutine(battle_manager.presentation.PresentationCoroutine(result));
        battle_manager.hud.OnPresentationEnd();
    }

    public void ResolveSkill(BattleResult result)
    {
        int roll = UnityEngine.Random.Range(0, 101);
        result.acc_base = skill_current_data.acc_base + GetStat(StatType.ACCURACY);
        result.acc_roll = roll;
        OnUseSkill(result);
        result.skill_fail = result.acc_roll <= result.acc_base || !skill_current.can_miss ? false : true;
        result.crit = roll <= GetStat(StatType.CRIT) + skill_current_data.crit_mod && skill_current_data.original_skill.can_crit;
        Debug.Log($"{result.acc_roll} {result.acc_base}");

        foreach (BattleChar n in ctx.Target)
        {
            int hitChance = result.acc_base - n.dodge;
            result.targets.Add(n);
            if (result.acc_roll > hitChance && skill_current_data.original_skill.can_dodge)
            {
                Debug.Log($"{n.name} desviou");
                result.dodge.Add(n);
                return;            
            }
            if(result.skill_fail )
            {
                Debug.Log($"{n.name} falhou a skill");
                result.dodge.Add(n);
                return;
            }
            Debug.Log($"{n.name} tomou a skill");
            result.hit.Add(n);
        }
    }

    public void SetSkill(SkillSO so)
    {
        skill_current = so;
    }
    #endregion

    #region Turn
    public virtual IEnumerator OnGoingTurn() { yield return null; }

    public virtual void SelectTarget(int index)
    {
        if (skill_current_data == null) { return; }
        if (index < 0 || index >= skill_current_data.targets.Count) return;
        ctx.Target.Clear();
        if (!skill_current.chose)
        {
            ctx.Target = skill_current_data.targets.ToList();
            skill_current_data.Prepare();
            CameraOnTargetPresset();
            return;
        }

        ctx.Target.Add(skill_current_data.targets[index]);
        skill_current_data.Prepare();
        CameraOnTargetPresset();
    }
    public virtual void ChooseSwapTarget() { }
    public void ConfirmSwapTarget(int index)
    {
        if (battle_manager == null) return;
        if (index == ctx.SelfPosition || index < 0 || index >= ctx.Party.Count) return;
        battle_manager.SwapPosition(this, index);
        step = TurnStep.Finish;
    }

    #endregion

    #region Turn Info

    void CameraOnTargetPresset()
    {
        if(ctx.Target.Count <= 0) return;  
        battle_manager.camera_controller.SetIntentionPresset(ctx.Self.tf, ctx.Target.Select(x => x.tf).ToList());
    }

    public void SetStep(TurnStep s)
    {
        step = s;
    }

    public void SetTarget(BattleChar c)
    {
        if (skill_current_data != null && skill_current_data.targets.Contains(c))
            ctx.Target.Clear();
        ctx.Target.Add(c);
    }
    
    public bool CanUseSkill(SkillSO so)
    {
        for (int i = 0; i < so.use_pos.Length; i++)
        {
            if (ctx.SelfPosition == so.use_pos[i]) return true;
        }
        return false;
    }

    #endregion

    #region Status
    

    public int GetSelfPos()
    {
        return ctx.SelfPosition;
    }

    public int GetBaseStat(StatType stat)
    {
        return stat switch
        {
            StatType.SPD => spd,
            StatType.DMG_MIN => damage_min,
            StatType.DMG_MAX => damage_max,
            StatType.PROTECT => protect,
            StatType.LIFE_CURRENT => life_current,
            StatType.LIFE_MAX => life_max,
            StatType.ACCURACY => accuracy,
            StatType.DODGE => dodge,
            StatType.CRIT => crit,
            StatType.MOVE => move,
            StatType.R_STUN => Resistences[0].value,
            StatType.R_DEBUFF => Resistences[1].value,
            StatType.R_BLEED => Resistences[2].value,
            StatType.R_POISON => Resistences[3].value,
            StatType.R_MOVE => Resistences[4].value,
            StatType.R_SANITY => Resistences[5].value,
            StatType.NOONE => 0,
            _ => 0
        };
    }

    public int GetStat(StatType stat)
    {
        int baseValue = GetBaseStat(stat);
        int modifier = GetStatsModifier(stat);

        float multiplier = 1f;

        if (runtimeStatMultipliers.TryGetValue(stat, out float runtimeModifier))
            multiplier = runtimeModifier;

        return Mathf.RoundToInt((baseValue + modifier) * multiplier);
    }

    #endregion

    #region Round
    public virtual void SetRound()
    {
        if (ctx.Target.Count >= 1) ctx.Target.Clear();
        OnStartTurn();
        OnStartMyTurn?.Invoke(this);
        battle_manager.camera_controller.SetStartRoundAxis(this);
    }

    public virtual void EndRound()
    {
        OnEndMyTurn?.Invoke();
    }

    public TurnStep CurrentStep()
    {
        return step;
    }
    #endregion

    public void OnPointerClick(PointerEventData eventData)
    {
    }

    protected virtual void Awake()
    {
        sprite_renderer = GetComponent<SpriteRenderer>();
        tf = GetComponent<Transform>(); 
    }
}
