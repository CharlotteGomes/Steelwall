
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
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
    [Header("References")]
    public BattleHud hud;
    public BattlePresentation presentation;
    public CameraController camera_controller;

    [Header("Prefabs")]
    [SerializeField] GameObject pj_prefab;
    [SerializeField] GameObject enemy_prefab;
    [SerializeField] GameObject tomb_prefab;

    [Header("Battle Setup")]
    [SerializeField] List<PJSO> pjs = new List<PJSO>();
    [SerializeField] List<EncounterSO> encounters = new List<EncounterSO>();

    [Header("Battle Slots")]
    [SerializeField] BattleChar[] pj_slot = new BattleChar[4];
    [SerializeField] BattleChar[] enemy_slot = new BattleChar[4];

    [Header("Initiative")]
    [SerializeField] List<BattleChar> initiative = new List<BattleChar>();
    [SerializeField] int initiative_index = 0;

    [Header("Wave Reward")]
    [SerializeField] GameObject rewardPanel;
    [SerializeField] Button fullHealCardButton;
    [SerializeField] Button healAndBuffCardButton;

    [Header("Defeat Screen")]
    [SerializeField] GameObject defeatPanel;
    [SerializeField] Button mainMenuButton;
    [SerializeField] string mainMenuSceneName = "MainMenu";

    [Header("UI")]
    [SerializeField] TMP_Text turn_text;
    [SerializeField] TMP_Text wave_text;

    public BattleChar current { get; private set; }

    public int turn { get; private set; } = 1;
    public int wave { get; private set; } = 0;

    private bool playersInitialized;
    private bool battleRunning;

    private bool waitingForRewardChoice;
    private bool rewardChoiceMade;
    private int selectedReward = -1;

    private EncounterSO currentEncounter;

    private HashSet<BattleChar> deathInProgress =
        new HashSet<BattleChar>();

    // =========================================================
    // INITIALIZATION
    // =========================================================

    void Awake()
    {
        if (rewardPanel != null)
            rewardPanel.SetActive(false);

        if (defeatPanel != null)
            defeatPanel.SetActive(false);

        if (fullHealCardButton != null)
            fullHealCardButton.onClick.AddListener(SelectFullHealCard);

        if (healAndBuffCardButton != null)
            healAndBuffCardButton.onClick.AddListener(SelectHealAndBuffCard);

        if (mainMenuButton != null)
            mainMenuButton.onClick.AddListener(ReturnToMainMenu);
    }

    void Start()
    {
        StartBattle();
    }

    void OnDestroy()
    {
        if (fullHealCardButton != null)
            fullHealCardButton.onClick.RemoveListener(SelectFullHealCard);

        if (healAndBuffCardButton != null)
            healAndBuffCardButton.onClick.RemoveListener(SelectHealAndBuffCard);

        if (mainMenuButton != null)
            mainMenuButton.onClick.RemoveListener(ReturnToMainMenu);
    }

    public void StartBattle()
    {
        if (battleRunning)
            return;

        if (pjs == null || pjs.Count == 0)
        {
            Debug.LogError("BattleManager: Nenhum jogador configurado!");
            return;
        }

        if (encounters == null || encounters.Count == 0)
        {
            Debug.LogError("BattleManager: Nenhum encontro configurado!");
            return;
        }

        wave = 0;
        turn = 1;
        initiative_index = 0;

        InitializePlayers();

        if (!HasLivingPlayers())
        {
            EndBattle(true);
            return;
        }

        battleRunning = true;

        if (!StartNextWave())
        {
            EndBattle();
            return;
        }

        StartCoroutine(TurnOrder());
    }

    // =========================================================
    // PLAYER INITIALIZATION
    // =========================================================

    void InitializePlayers()
    {
        if (playersInitialized)
            return;

        int amount = Mathf.Min(pjs.Count, pj_slot.Length);

        for (int i = 0; i < amount; i++)
        {
            if (pjs[i] == null)
                continue;

            GameObject pj = Instantiate(pj_prefab);

            PjController ctrl = pj.GetComponent<PjController>();

            if (ctrl == null)
            {
                Debug.LogError("Pj prefab não possui PjController!");
                Destroy(pj);
                continue;
            }

            PJData data = new PJData(pjs[i]);

            InitiateCharacter(ctrl, data);
            PlaceCharacters(ctrl);
        }

        playersInitialized = true;
    }

    // =========================================================
    // ENCOUNTERS / WAVES
    // =========================================================

    EncounterSO SelectRandomEncounter()
    {
        List<EncounterSO> validEncounters = encounters
            .Where(e => e != null &&
                        e.enemies != null &&
                        e.enemies.Any(enemy => enemy != null))
            .ToList();

        if (validEncounters.Count == 0)
        {
            Debug.LogError("BattleManager: Nenhum encontro válido encontrado!");
            return null;
        }

        int randomIndex = Random.Range(0, validEncounters.Count);

        return validEncounters[randomIndex];
    }

    bool StartNextWave()
    {
        currentEncounter = SelectRandomEncounter();

        if (currentEncounter == null)
            return false;

        ClearEnemySlots();

        initiative.Clear();

        // Mantém as mesmas instâncias dos jogadores vivos.
        foreach (BattleChar pj in pj_slot)
        {
            if (pj != null &&
                pj is PjController &&
                pj.CheckAlive())
            {
                initiative.Add(pj);
            }
        }

        // Instancia os inimigos do encontro selecionado.
        int amount = Mathf.Min(
            currentEncounter.enemies.Count,
            enemy_slot.Length
        );

        for (int i = 0; i < amount; i++)
        {
            EnemySO enemySO = currentEncounter.enemies[i];

            if (enemySO == null)
                continue;

            GameObject enemyObject = Instantiate(enemy_prefab);

            EnemyController ctrl =
                enemyObject.GetComponent<EnemyController>();

            if (ctrl == null)
            {
                Debug.LogError("Enemy prefab não possui EnemyController!");
                Destroy(enemyObject);
                continue;
            }

            EnemyData data = new EnemyData(enemySO);

            InitiateCharacter(ctrl, data);
            PlaceCharacters(ctrl);
        }

        if (!HasLivingEnemies())
        {
            Debug.LogError(
                $"O encontro {currentEncounter.name} não gerou inimigos!"
            );

            return false;
        }

        wave++;
        turn = 1;
        initiative_index = 0;
        current = null;

        SetInitiative();

        SetCharacterSpriteRender();
        SetContext();
        SetAllPosition();

        if (hud != null)
        {
            hud.lifeManager.DeleteBars();

            hud.SetCharacters(pj_slot[0], enemy_slot[0]);

            hud.lifeManager.SpawnBars(initiative);

            foreach (BattleChar character in pj_slot)
            {
                if (character is BattleTomb tomb)
                    hud.lifeManager.IndividualSpawn(tomb);
            }

            SetStatusBar();
        }

        UpdateRoundText();

        Debug.Log(
            $"Onda {wave} iniciada! Encontro: {currentEncounter.name}"
        );

        return true;
    }

    void ClearEnemySlots()
    {
        for (int i = 0; i < enemy_slot.Length; i++)
        {
            BattleChar character = enemy_slot[i];

            if (character != null)
                Destroy(character.gameObject);

            enemy_slot[i] = null;
        }
    }

    // =========================================================
    // BATTLE FLOW
    // =========================================================

    IEnumerator TurnOrder()
    {
        while (battleRunning)
        {
            yield return StartCoroutine(ProcessDeadCharacters());

            if (!battleRunning)
                yield break;

            bool playersAlive = HasLivingPlayers();
            bool enemiesAlive = HasLivingEnemies();

            // Ambos os lados foram eliminados.
            if (!playersAlive && !enemiesAlive)
            {
                Debug.Log("Empate! Todos os personagens foram derrotados.");

                EndBattle(true);
                yield break;
            }

            // Derrota dos jogadores.
            if (!playersAlive)
            {
                Debug.Log("Todos os jogadores foram derrotados!");

                EndBattle(true);
                yield break;
            }

            // Vitória dos jogadores na onda atual.
            if (!enemiesAlive)
            {
                Debug.Log($"Onda {wave} concluída!");

                yield return new WaitForSeconds(1f);

                // Aguarda o jogador escolher uma carta.
                yield return StartCoroutine(ShowWaveReward());

                if (!battleRunning)
                    yield break;

                // A próxima onda só começa após a escolha.
                if (!StartNextWave())
                {
                    EndBattle();
                    yield break;
                }

                continue;
            }

            if (initiative.Count == 0)
            {
                Debug.LogError("BattleManager: Iniciativa vazia!");
                EndBattle();
                yield break;
            }

            if (initiative_index >= initiative.Count)
                initiative_index = 0;

            SetCurrent(initiative_index);

            BattleChar acting = current;

            if (acting == null)
            {
                yield return null;
                continue;
            }

            // Início do turno.
            hud.OnStartTurn(acting);

            acting.SetRound();

            RefreshHUD();
            UpdateRoundText();

            yield return new WaitForSeconds(0.5f);

            // Executa a ação.
            if (acting != null && initiative.Contains(acting))
                yield return StartCoroutine(acting.OnGoingTurn());

            if (!battleRunning)
                yield break;

            // Finaliza o turno.
            if (acting != null)
            {
                acting.OnEndTurn();
                hud.UnsubscribeEvents(acting);
            }

            int actingIndex = initiative.IndexOf(acting);

            if (actingIndex >= 0)
            {
                initiative_index = actingIndex + 1;
            }
            else
            {
                initiative_index = Mathf.Clamp(
                    initiative_index,
                    0,
                    initiative.Count
                );
            }

            if (initiative_index >= initiative.Count)
            {
                initiative_index = 0;
                turn++;
            }

            RefreshHUD();

            camera_controller.SetEndRoundAxis();

            yield return StartCoroutine(SyncVisualPositions());

            yield return StartCoroutine(ProcessDeadCharacters());
        }
    }

    // =========================================================
    // END BATTLE / DEFEAT
    // =========================================================

    public void EndBattle(bool showDefeatScreen = false)
    {
        battleRunning = false;
        current = null;

        waitingForRewardChoice = false;
        rewardChoiceMade = false;

        // Garante que o jogo não fique pausado.
        Time.timeScale = 1f;

        if (rewardPanel != null)
            rewardPanel.SetActive(false);

        if (hud != null)
        {
            hud.lifeManager.DeleteBars();
            hud.statusBarManager.ClearBar();
        }

        if (defeatPanel != null)
        {
            defeatPanel.SetActive(showDefeatScreen);
        }
        else if (showDefeatScreen)
        {
            Debug.LogError(
                "BattleManager: Defeat Panel não foi configurado no Inspector!"
            );
        }

        UpdateRoundText();

        if (showDefeatScreen)
        {
            Debug.Log("TELA DE DERROTA EXIBIDA!");

            // Seleciona o botão para permitir navegação por controle/teclado.
            if (mainMenuButton != null &&
                EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(
                    mainMenuButton.gameObject
                );
            }
        }

        Debug.Log($"Combate encerrado na onda {wave}!");
    }

    public void ReturnToMainMenu()
    {
        if (string.IsNullOrWhiteSpace(mainMenuSceneName))
        {
            Debug.LogError(
                "BattleManager: Nome da cena do menu principal não configurado!"
            );

            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
        {
            Debug.LogError(
                $"A cena '{mainMenuSceneName}' não está disponível nas cenas do projeto!"
            );

            return;
        }

        Time.timeScale = 1f;

        Debug.Log("Voltando ao menu principal...");

        SceneManager.LoadScene(mainMenuSceneName);
    }

    // =========================================================
    // WAVE REWARD
    // =========================================================

    IEnumerator ShowWaveReward()
    {
        if (rewardPanel == null ||
            fullHealCardButton == null ||
            healAndBuffCardButton == null)
        {
            Debug.LogError(
                "BattleManager: Configure o painel e os dois botões de recompensa!"
            );

            EndBattle();
            yield break;
        }

        waitingForRewardChoice = true;
        rewardChoiceMade = false;
        selectedReward = -1;

        rewardPanel.SetActive(true);

        while (!rewardChoiceMade && battleRunning)
        {
            yield return null;
        }

        rewardPanel.SetActive(false);

        waitingForRewardChoice = false;

        if (!battleRunning)
            yield break;

        ApplyWaveReward(selectedReward);
    }

    public void SelectFullHealCard()
    {
        if (!waitingForRewardChoice || rewardChoiceMade)
            return;

        selectedReward = 0;
        rewardChoiceMade = true;

        Debug.Log("Carta escolhida: Restauração completa.");
    }

    public void SelectHealAndBuffCard()
    {
        if (!waitingForRewardChoice || rewardChoiceMade)
            return;

        selectedReward = 1;
        rewardChoiceMade = true;

        Debug.Log("Carta escolhida: Cura parcial e aprimoramento.");
    }

    void ApplyWaveReward(int reward)
    {
        foreach (BattleChar character in pj_slot)
        {
            if (character == null)
                continue;

            if (character is not PjController)
                continue;

            if (!character.CheckAlive())
                continue;

            switch (reward)
            {
                case 0:
                    character.SendMessage(
                        "RewardFullHealAndCleanse",
                        SendMessageOptions.DontRequireReceiver
                    );
                    break;

                case 1:
                    character.SendMessage(
                        "RewardHealAndBuff",
                        SendMessageOptions.DontRequireReceiver
                    );
                    break;
            }
        }
    }

    // =========================================================
    // BATTLE STATE
    // =========================================================

    bool HasLivingPlayers()
    {
        return pj_slot.Any(character =>
            character != null &&
            character is PjController &&
            character.CheckAlive()
        );
    }

    bool HasLivingEnemies()
    {
        return enemy_slot.Any(character =>
            character != null &&
            character is EnemyController &&
            character.CheckAlive()
        );
    }

    public void CheckCharactersAlive()
    {
        StartCoroutine(ProcessDeadCharacters());
    }

    IEnumerator ProcessDeadCharacters()
    {
        List<BattleChar> deadCharacters = new List<BattleChar>();

        foreach (BattleChar character in GetAllSlottedCharacters())
        {
            if (character == null)
                continue;

            if (!character.CheckAlive() &&
                !deathInProgress.Contains(character))
            {
                if (!deadCharacters.Contains(character))
                    deadCharacters.Add(character);
            }
        }

        foreach (BattleChar character in deadCharacters)
        {
            yield return StartCoroutine(CharacterDeath(character));
        }
    }

    IEnumerable<BattleChar> GetAllSlottedCharacters()
    {
        foreach (BattleChar character in pj_slot)
        {
            if (character != null)
                yield return character;
        }

        foreach (BattleChar character in enemy_slot)
        {
            if (character != null)
                yield return character;
        }
    }

    // =========================================================
    // INITIATIVE
    // =========================================================

    void SetCurrent(int i)
    {
        if (initiative.Count == 0)
        {
            current = null;
            return;
        }

        if (i >= initiative.Count)
        {
            initiative_index = 0;
            current = initiative[0];
            return;
        }

        current = initiative[i];
    }

    void SetInitiative()
    {
        initiative = initiative
            .Where(character => character != null)
            .OrderByDescending(character =>
                character.GetStat(StatType.SPD))
            .ToList();
    }

    public void InitiativeRemove(BattleChar b)
    {
        int index = initiative.IndexOf(b);

        if (index < 0)
            return;

        initiative.RemoveAt(index);

        if (index < initiative_index)
            initiative_index--;

        initiative_index = Mathf.Max(0, initiative_index);
    }

    // =========================================================
    // CHARACTER SPAWNING
    // =========================================================

    void InitiateCharacter(BattleChar b, BattleCharData data)
    {
        if (b == null)
            return;

        initiative.Add(b);

        b.SetBattleChar(data);
        b.SetBattleManager(this);
        b.InitStats();
    }

    public void PlaceCharacters(BattleChar character)
    {
        if (character == null)
            return;

        BattleChar[] slots = character is EnemyController
            ? enemy_slot
            : pj_slot;

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null)
                continue;

            slots[i] = character;
            return;
        }

        Debug.LogError(
            $"Não existe espaço disponível para {character.name}!"
        );
    }

    public bool CheckOccupyPos(BattleChar[] list, int pos)
    {
        return list[pos] != null;
    }

    // =========================================================
    // CHARACTER PRESENTATION
    // =========================================================

    void SetCharacterSpriteRender()
    {
        for (int i = 0; i < pj_slot.Length; i++)
        {
            if (pj_slot[i] == null)
                continue;

            BattleChar pj = pj_slot[i];

            pj.sprite_renderer.sortingOrder = 100 + (-1 * i);
            pj.sprite_renderer.flipX = pj is BattleTomb;
        }

        for (int i = 0; i < enemy_slot.Length; i++)
        {
            if (enemy_slot[i] == null)
                continue;

            BattleChar enemy = enemy_slot[i];

            enemy.sprite_renderer.sortingOrder = 100 + (-1 * i);
            enemy.sprite_renderer.flipX = enemy is not BattleTomb;
        }
    }

    void SetStatusBar()
    {
        hud.statusBarManager.ClearBar();

        foreach (BattleChar character in GetAllSlottedCharacters())
        {
            if (character != null)
                hud.statusBarManager.CreateStatusBar(character);
        }
    }

    void SetContext()
    {
        List<BattleChar> off = new List<BattleChar>();

        for (int i = 0; i < pj_slot.Length; i++)
        {
            BattleChar character = pj_slot[i];

            if (character == null || off.Contains(character))
                continue;

            character.CreateContext(
                pj_slot.Where(b => b != null).ToList(),
                enemy_slot.Where(b => b != null).ToList(),
                i
            );

            off.Add(character);
        }

        for (int i = 0; i < enemy_slot.Length; i++)
        {
            BattleChar character = enemy_slot[i];

            if (character == null || off.Contains(character))
                continue;

            character.CreateContext(
                enemy_slot.Where(b => b != null).ToList(),
                pj_slot.Where(b => b != null).ToList(),
                i
            );

            off.Add(character);
        }
    }

    void SetAllPosition()
    {
        for (int i = 0; i < pj_slot.Length; i++)
        {
            if (pj_slot[i] != null)
                pj_slot[i].transform.position = GetWorldPos(i, pj_slot[i]);
        }

        for (int i = 0; i < enemy_slot.Length; i++)
        {
            if (enemy_slot[i] != null)
                enemy_slot[i].transform.position = GetWorldPos(i, enemy_slot[i]);
        }
    }

    Vector3 GetWorldPos(int i, BattleChar character)
    {
        if (enemy_slot.Contains(character))
        {
            return (Vector3)(i * 2.5f * Vector2.right)
                + new Vector3(3, -1.25f, -8f);
        }

        return (Vector3)(i * 2.5f * Vector2.left)
            + new Vector3(-3, -1.25f, -8f);
    }

    // =========================================================
    // POSITION SYNCHRONIZATION
    // =========================================================

    IEnumerator SyncVisualPositions()
    {
        List<Coroutine> movements = new List<Coroutine>();

        for (int i = 0; i < pj_slot.Length; i++)
        {
            if (pj_slot[i] == null)
                continue;

            Vector3 targetPos = GetWorldPos(i, pj_slot[i]);

            movements.Add(
                StartCoroutine(
                    MoveToPosition(pj_slot[i].transform, targetPos)
                )
            );
        }

        for (int i = 0; i < enemy_slot.Length; i++)
        {
            if (enemy_slot[i] == null)
                continue;

            Vector3 targetPos = GetWorldPos(i, enemy_slot[i]);

            movements.Add(
                StartCoroutine(
                    MoveToPosition(enemy_slot[i].transform, targetPos)
                )
            );
        }

        foreach (Coroutine movement in movements)
            yield return movement;
    }

    IEnumerator MoveToPosition(Transform tf, Vector3 target)
    {
        if (tf == null)
            yield break;

        Vector3 start = tf.position;

        float duration = 0.4f;
        float time = 0f;

        while (time < duration)
        {
            if (tf == null)
                yield break;

            time += Time.deltaTime;

            float t = time / duration;
            t = Mathf.SmoothStep(0f, 1f, t);

            tf.position = Vector3.Lerp(start, target, t);

            if (hud != null)
            {
                hud.lifeManager.MoveBars();
                hud.statusBarManager.UpdatePos();
            }

            yield return null;
        }

        if (tf != null)
            tf.position = target;

        if (hud != null)
            hud.statusBarManager.UpdatePos();
    }

    // =========================================================
    // CHARACTER MOVEMENT
    // =========================================================

    public void SwapPosition(BattleChar c, int pos)
    {
        if (c == null)
            return;

        if (pos < 0 || pos >= 4)
            return;

        if (c is PjController)
            MoveCharacterInSlots(pj_slot, c, pos);

        if (c is EnemyController)
            MoveCharacterInSlots(enemy_slot, c, pos);

        SetCharacterSpriteRender();
        SetContext();
        SetAllPosition();
    }

    void MoveCharacterInSlots(
        BattleChar[] slots,
        BattleChar character,
        int pos)
    {
        List<BattleChar> characters = slots
            .Where(x => x != null && x != character)
            .ToList();

        characters.Insert(
            Mathf.Clamp(pos, 0, characters.Count),
            character
        );

        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = i < characters.Count
                ? characters[i]
                : null;
        }
    }

    public void SlotRemove(BattleChar b)
    {
        for (int i = 0; i < 4; i++)
        {
            if (pj_slot[i] == b)
                pj_slot[i] = null;

            if (enemy_slot[i] == b)
                enemy_slot[i] = null;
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

    // =========================================================
    // DEATH
    // =========================================================

    IEnumerator CharacterDeath(BattleChar b)
    {
        if (b == null || deathInProgress.Contains(b))
            yield break;

        deathInProgress.Add(b);

        // Descobre o lado e a posição consultando os slots reais.
        // BattleTomb não é necessariamente um EnemyController ou PjController.
        bool wasEnemy = enemy_slot.Contains(b);
        bool wasTomb = b is BattleTomb;
        int selfPosition = GetPosition(b);

        // Mantém um fallback para personagens que ainda tenham contexto,
        // mas não estejam mais registrados nos arrays de slots.
        if (selfPosition < 0)
            selfPosition = b.GetSelfPos();

        InitiativeRemove(b);
        SlotRemove(b);
        HudRemoveCharInfo(b);

        // Personagens comuns deixam uma Tumba no lugar. Objetos e Tumbas não.
        if (b is not BattleObjects && !wasTomb)
            SpawnTomb(wasEnemy, selfPosition);

        // Quando uma Tumba é destruída, fecha o espaço vazio aproximando
        // os demais ocupantes do centro, sem alterar a ordem entre eles.
        if (wasTomb)
        {
            BattleChar[] sideSlots = wasEnemy ? enemy_slot : pj_slot;
            CompactSlots(sideSlots);
        }

        SetCharacterSpriteRender();
        SetContext();

        // CharacterDeath agenda a destruição do GameObject. A movimentação
        // é feita depois da remoção lógica e acompanha os slots já compactados.
        b.CharacterDeath();

        yield return StartCoroutine(SyncVisualPositions());

        if (hud != null && hud.lifeManager != null)
            hud.lifeManager.MoveBars();

        deathInProgress.Remove(b);

        yield return null;
    }

    /// <summary>
    /// Remove espaços vazios entre os personagens de um lado da batalha.
    /// O índice 0 é sempre o espaço mais próximo do centro da arena.
    /// A ordem relativa dos personagens é preservada.
    /// </summary>
    void CompactSlots(BattleChar[] slots)
    {
        if (slots == null)
            return;

        List<BattleChar> occupants = slots
            .Where(character => character != null)
            .ToList();

        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = i < occupants.Count
                ? occupants[i]
                : null;
        }
    }

    void SpawnTomb(bool wasEnemy, int position)
    {
        if (tomb_prefab == null)
        {
            Debug.LogError("BattleManager: Prefab da Tumba não foi configurado!");
            return;
        }

        GameObject tombObject = Instantiate(tomb_prefab);

        BattleTomb tomb = tombObject.GetComponent<BattleTomb>();

        if (tomb == null)
        {
            Debug.LogError("Tomb prefab não possui BattleTomb!");
            Destroy(tombObject);
            return;
        }

        BattleChar[] slots = wasEnemy ? enemy_slot : pj_slot;

        if (slots == null || slots.Length == 0)
        {
            Debug.LogError("BattleManager: Não existem slots disponíveis para posicionar a Tumba!");
            Destroy(tombObject);
            return;
        }

        // Prioriza o mesmo slot ocupado pelo personagem que morreu.
        position = Mathf.Clamp(position, 0, slots.Length - 1);

        // Caso esse slot tenha sido ocupado nesse intervalo, procura outro vazio.
        if (slots[position] != null)
            position = System.Array.IndexOf(slots, null);

        if (position < 0)
        {
            Debug.LogWarning("BattleManager: Não há slot livre para posicionar a Tumba.");
            Destroy(tombObject);
            return;
        }

        // Registra a Tumba no lado correto ANTES de calcular a posição.
        // GetWorldPos identifica o lado verificando em qual array ela está.
        slots[position] = tomb;
        tomb.transform.position = GetWorldPos(position, tomb);

        // A HUD é criada somente depois que a Tumba já está no lugar correto.
        if (hud != null)
        {
            if (hud.lifeManager != null)
                hud.lifeManager.IndividualSpawn(tomb);

            if (hud.statusBarManager != null)
                hud.statusBarManager.CreateStatusBar(tomb);
        }
    }

    // =========================================================
    // UI
    // =========================================================

    public void RefreshHUD()
    {
        hud.RefreshHUD();
    }

    void UpdateRoundText()
    {
        if (wave_text != null)
            wave_text.text = $"{wave}";

        if (turn_text != null)
            turn_text.text = $"{turn}";
    }
}
