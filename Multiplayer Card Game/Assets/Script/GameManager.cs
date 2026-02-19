using Mirror;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class GameManager : NetworkBehaviour
{
    public static GameManager Instance;

    public NetworkConnectionToClient P1Connection;
    public NetworkConnectionToClient P2Connection;

    public int currentTurn = 0;
    public int p1Score = 0;
    public int p2Score = 0;

    private List<int> p1FoldedCards = new List<int>();
    private List<int> p2FoldedCards = new List<int>();

    [Header("UI References")]
    public Transform opponentPanel, myPlayArea, handPanel;
    public GameObject cardPrefab;
    public Transform centerStage;
    public TextMeshProUGUI myScoreText;
    public TextMeshProUGUI opScoreText;
    public TextMeshProUGUI manaText;
    public TextMeshProUGUI turnText; 
    public TextMeshProUGUI timerText;

    private bool p1Ready = false;
    private bool p2Ready = false;

    
    private float turnTimer = 30f;

    public enum GameState { Waiting, TurnActive, Revealing, GameOver }
    public GameState currentState = GameState.Waiting;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Update()
    {
        if (currentState == GameState.TurnActive)
        {
            turnTimer -= Time.deltaTime;

            // Sync Visual Timer UI
            if (timerText) timerText.text = $"Time: {Mathf.CeilToInt(Mathf.Max(0, turnTimer))}s";

            // Server enforces the deadline
            if (isServer && turnTimer <= 0)
            {
                ForceEndTurn();
            }
        }
    }

    void ForceEndTurn()
    {
        if (currentState != GameState.TurnActive) return;

        Debug.Log("Time Expired! Auto-Folding for lagging players.");
        if (!p1Ready) { p1FoldedCards.Clear(); p1Ready = true; } 
        if (!p2Ready) { p2FoldedCards.Clear(); p2Ready = true; } 

        CheckIfBothReady();
    }

    // --- SERVER LOGIC ---

    public void HandleServerAction(NetworkConnectionToClient conn, GameMessage msg)
    {
        Debug.Log($"5. Manager Received Action: {msg.action}");
        if (msg.action == "fold")
        {
            FoldPayload data = JsonUtility.FromJson<FoldPayload>(msg.payload);

            if (conn == P1Connection)
            {
                p1FoldedCards = data.cardIds;
                p1Ready = true; // Mark P1 as definitively ready
            }
            else if (conn == P2Connection)
            {
                p2FoldedCards = data.cardIds;
                p2Ready = true; // Mark P2 as definitively ready
            }
            OpponentReadyPayload opPayload = new OpponentReadyPayload
            {
                count = data.cardIds.Count,
                opponentId = (conn == P1Connection) ? "P1" : "P2"
            };
            string opJson = JsonUtility.ToJson(new GameMessage { action = "opponentReady", payload = JsonUtility.ToJson(opPayload) });
            RpcBroadcast(opJson);

            if (conn == P1Connection && P2Connection == null)
            {
                p2FoldedCards = (currentTurn == 1) ? new List<int>() : new List<int> { 1 };
                p2Ready = true;

                OpponentReadyPayload ghostPayload = new OpponentReadyPayload { count = p2FoldedCards.Count, opponentId = "P2" };
                RpcBroadcast(JsonUtility.ToJson(new GameMessage { action = "opponentReady", payload = JsonUtility.ToJson(ghostPayload) }));
            }

            CheckIfBothReady();
        }
        if (conn == P1Connection) Debug.Log("Identified as Player 1");
        else if (conn == P2Connection) Debug.Log("Identified as Player 2");
        else Debug.LogWarning("WARNING: Unknown Player Connection! Did RegisterPlayer run?");

        Debug.Log($"Player folded...");
    }

    public void RegisterPlayer(NetworkConnectionToClient conn)
    {
        if (P1Connection == null) P1Connection = conn;
        else if (P2Connection == null) P2Connection = conn;

        Debug.Log("Player Registered on Server.");
        if (isServer && currentTurn == 0)
        {
            StartNextTurn();
        }
    }

    void CheckIfBothReady()
    {
        if (p1Ready && p2Ready && currentState == GameState.TurnActive)
        {
            Debug.Log("Both Players Ready. Locking Time. Entering Reveal Phase.");
            currentState = GameState.Revealing;
            StartCoroutine(RevealPhaseRoutine());
        }
    }

    IEnumerator RevealPhaseRoutine()
    {
        bool p1HasInitiative = (p1Score > p2Score) || (p1Score == p2Score && Random.value > 0.5f);

        Debug.Log($"Initiative: {(p1HasInitiative ? "Player 1" : "Player 2")}");

        var firstPlayerCards = p1HasInitiative ? p1FoldedCards : p2FoldedCards;
        var secondPlayerCards = p1HasInitiative ? p2FoldedCards : p1FoldedCards;

        string firstPid = p1HasInitiative ? "P1" : "P2";
        string secondPid = p1HasInitiative ? "P2" : "P1";

        int maxCards = Mathf.Max(firstPlayerCards.Count, secondPlayerCards.Count);
        for (int i = 0; i < maxCards; i++)
        {
            // A. Initiative Player Reveals
            if (i < firstPlayerCards.Count)
            {
                int cardId = firstPlayerCards[i];
                yield return StartCoroutine(ProcessCardReveal(firstPid, cardId, p1HasInitiative));
            }

            // B. Opponent Reveals
            if (i < secondPlayerCards.Count)
            {
                int cardId = secondPlayerCards[i];
                yield return StartCoroutine(ProcessCardReveal(secondPid, cardId, !p1HasInitiative));
            }
        }

        // 3. End Turn
        Debug.Log("Turn Complete. Resetting Board.");
        p1FoldedCards.Clear();
        p2FoldedCards.Clear();

        Debug.Log("Turn Complete. Preparing next cycle...");

        yield return new WaitForSeconds(1.5f);

        Debug.Log($"Turn {currentTurn} Complete.");

        if (currentTurn >= 6)
        {
            currentState = GameState.GameOver;
            EndGame();
        }
        else
        {
            StartNextTurn();
        }
    }

    IEnumerator ProcessCardReveal(string pid, int cardId, bool isP1Card)
    {
        string json = ConstructRevealJSON(pid, cardId);
        RpcBroadcast(json);

        CardData data = CardDatabase.Instance.allCards.Find(x => x.id == cardId);
        if (data != null)
        {
            // 1. Calculate Base Power (DoublePower applied here due to order of operations)
            int finalPower = data.power;
            if (data.ability.type == "DoublePower") finalPower *= 2;

            // 2. Add Power to Score
            if (isP1Card) p1Score += finalPower;
            else p2Score += finalPower;

            // 3. Execute the specific Ability payload
            ICardAbility ability = AbilityFactory.GetAbility(data.ability.type);
            ability.Execute(data.ability.value, isP1Card);

            RpcBroadcast(ConstructScoreJSON()); // Sync Score
        }
        yield return new WaitForSeconds(2.0f);
    }

    // --- CLIENT LOGIC ---

    // We need to track created card objects to flip them later
    // Key: "P1_CardID" -> Value: The GameObject
    private Dictionary<string, CardDisplay> cardMap = new Dictionary<string, CardDisplay>();

    public void HandleClientAction(GameMessage msg)
    {

        Debug.Log("Client Handling: " + msg.action);

        if (msg.action == "startTurn")
        {
            // Sync the client's state machine
            currentState = GameState.TurnActive;
            turnTimer = 30f;
            if (turnText) turnText.text = $"Turn: {currentTurn} / 6";

            // --- 1. SELECTIVE GARBAGE COLLECTION ---
            // Destroy ONLY the cards the player selected last turn
            if (PlayerManager.LocalPlayer != null)
            {
                PlayerManager.LocalPlayer.RemoveSelectedCardsFromHand();
            }
            // ---------------------------------------

            // --- 2. Drawing Cards ---
            if (handPanel != null && CardDatabase.Instance != null)
            {
                if (currentTurn == 1)
                {
                    // The Initial Download: Fill the starting hand to 5 cards
                    while (handPanel.childCount < 5)
                    {
                        CardDatabase.Instance.DrawCard();
                    }
                }
                else
                {
                    if (handPanel.childCount < 5)
                    {
                        CardDatabase.Instance.DrawCard();
                    }
                    else
                    {
                        Debug.Log("Buffer Full: Hand already contains 5 cards. No new card drawn.");
                    }
                }
            }
            // ----------------------------------------------

            UpdateManaUI(0, currentTurn);
        }
        else if (msg.action == "opponentReady")
        {
            OpponentReadyPayload data = JsonUtility.FromJson<OpponentReadyPayload>(msg.payload);
            string myId = isServer ? "P1" : "P2";

            if (data.opponentId == myId)
            {
                if (PlayerManager.LocalPlayer != null)
                {
                    PlayerManager.LocalPlayer.RemoveSelectedCardsFromHand();
                }
            }
            else
            {
                for (int i = 0; i < data.count; i++)
                {
                    GameObject card = Instantiate(cardPrefab);
                    card.transform.SetParent(opponentPanel, false);
                    card.transform.localScale = Vector3.one;
                    card.transform.localRotation = Quaternion.identity;
                    card.GetComponent<CardDisplay>().SetFaceDown(true);
                }
            }
        }
        else if (msg.action == "revealSingleCard")
        {
            RevealPayload data = JsonUtility.FromJson<RevealPayload>(msg.payload);
            RevealCard(data.playerId, data.cardId);
        }
        else if (msg.action == "scoreUpdate")
        {
            ScorePayload data = JsonUtility.FromJson<ScorePayload>(msg.payload);
            myScoreText.text = "P1 Score: " + data.p1Score;
            opScoreText.text = "P2 Score: " + data.p2Score;
        }
    }

    public void UpdateManaUI(int used, int max)
    {
        if (manaText) manaText.text = $"Mana: {used}/{max}";
    }

    void SpawnFaceDownCards(int count, string playerId)
    {
        for (int i = 0; i < count; i++)
        {
            GameObject newCard = Instantiate(cardPrefab, opponentPanel);
            CardDisplay display = newCard.GetComponent<CardDisplay>();

            display.SetFaceDown(true);
        }
    }

    void RevealCard(string playerId, int cardId)
    {
        CardData data = CardDatabase.Instance.allCards.Find(x => x.id == cardId);
        if (data == null) return;

        string myId = isServer ? "P1" : "P2";
        Transform targetPanel = (playerId == myId) ? myPlayArea : opponentPanel;

        // Find the first un-flipped card and reveal it IN PLACE
        foreach (Transform child in targetPanel)
        {
            CardDisplay display = child.GetComponent<CardDisplay>();
            if (display != null && display.cardBackObj.activeSelf)
            {
                display.Setup(data);
                display.SetFaceDown(false); 
                break;
            }
        }
    }

    // --- HELPERS ---

    [ClientRpc]
    public void RpcBroadcast(string jsonString)
    {
        GameMessage msg = JsonUtility.FromJson<GameMessage>(jsonString);
        if (Instance != null) Instance.HandleClientAction(msg);
    }

    private string ConstructRevealJSON(string pid, int cid)
    {
        RevealPayload payload = new RevealPayload { playerId = pid, cardId = cid };
        GameMessage msg = new GameMessage { action = "revealSingleCard", payload = JsonUtility.ToJson(payload) };
        return JsonUtility.ToJson(msg);
    }

    private string ConstructScoreJSON()
    {
        ScorePayload payload = new ScorePayload { p1Score = p1Score, p2Score = p2Score };
        GameMessage msg = new GameMessage { action = "scoreUpdate", payload = JsonUtility.ToJson(payload) };
        return JsonUtility.ToJson(msg);
    }

    private void StartNextTurn()
    {
        currentTurn++;
        p1Ready = false;
        p2Ready = false;

        turnTimer = 30f;
        currentState = GameState.TurnActive;

        Debug.Log($"--- SERVER STARTING TURN {currentTurn} ---");

        // Broadcast to clients
        string json = JsonUtility.ToJson(new GameMessage { action = "startTurn", payload = "" });
        RpcBroadcast(json);
    }

    private void EndGame()
    {
        Debug.Log("GAME OVER");
        // Determine the Winner
        string winner = (p1Score > p2Score) ? "Player 1 Wins!" : (p2Score > p1Score) ? "Player 2 Wins!" : "Draw!";
        Debug.Log(winner);
    }

    [System.Serializable]
    public class OpponentReadyPayload
    {
        public int count;
        public string opponentId;
    }
}