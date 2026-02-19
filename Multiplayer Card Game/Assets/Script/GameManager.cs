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

    public int currentTurn = 1;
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
        // The Inexorable March of Time (The 30s Timer)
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
        if (!p1Ready) { p1FoldedCards.Clear(); p1Ready = true; } // Folds 0 cards
        if (!p2Ready) { p2FoldedCards.Clear(); p2Ready = true; } // Folds 0 cards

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

            // Tell clients to spawn face-down cards
            OpponentReadyPayload opPayload = new OpponentReadyPayload
            {
                count = data.cardIds.Count,
                opponentId = (conn == P1Connection) ? "P1" : "P2"
            };
            string opJson = JsonUtility.ToJson(new GameMessage { action = "opponentReady", payload = JsonUtility.ToJson(opPayload) });
            RpcBroadcast(opJson);

            // GHOST CHEAT (Only if P2 is missing)
            if (conn == P1Connection && P2Connection == null)
            {
                // Ghost plays 0 cards if it's turn 1 to prevent deadlock, or 1 card if Turn > 1
                p2FoldedCards = (currentTurn == 1) ? new List<int>() : new List<int> { 1 };
                p2Ready = true;

                OpponentReadyPayload ghostPayload = new OpponentReadyPayload { count = p2FoldedCards.Count, opponentId = "P2" };
                RpcBroadcast(JsonUtility.ToJson(new GameMessage { action = "opponentReady", payload = JsonUtility.ToJson(ghostPayload) }));
            }

            CheckIfBothReady();
        }
        // Add this to check if Registration worked:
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

        // THE BIG BANG: Start the universe when the host connects!
        if (isServer && currentTurn == 0)
        {
            StartNextTurn();
        }
    }

    void CheckIfBothReady()
    {
        // The Mutex: Proceed ONLY if both are ready AND we are actively in a turn
        if (p1Ready && p2Ready && currentState == GameState.TurnActive)
        {
            Debug.Log("Both Players Ready. Locking Time. Entering Reveal Phase.");
            currentState = GameState.Revealing; // Lock the timeline
            StartCoroutine(RevealPhaseRoutine());
        }
    }

    IEnumerator RevealPhaseRoutine()
    {
        //[cite_start]// 1. Initiative Check (Higher score goes first) [cite: 37, 38]
        bool p1HasInitiative = (p1Score > p2Score) || (p1Score == p2Score && Random.value > 0.5f);

        Debug.Log($"Initiative: {(p1HasInitiative ? "Player 1" : "Player 2")}");

        // Assign turns based on Initiative
        var firstPlayerCards = p1HasInitiative ? p1FoldedCards : p2FoldedCards;
        var secondPlayerCards = p1HasInitiative ? p2FoldedCards : p1FoldedCards;

        string firstPid = p1HasInitiative ? "P1" : "P2";
        string secondPid = p1HasInitiative ? "P2" : "P1";

        int maxCards = Mathf.Max(firstPlayerCards.Count, secondPlayerCards.Count);

        //[cite_start]// 2. The Alternating Reveal Loop [cite: 45]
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
                // Note: If first was P1, second is P2 (so isMyCard = false relative to P1 logic)
                yield return StartCoroutine(ProcessCardReveal(secondPid, cardId, !p1HasInitiative));
            }
        }

        // 3. End Turn
        Debug.Log("Turn Complete. Resetting Board.");
        p1FoldedCards.Clear();
        p2FoldedCards.Clear();

        currentTurn++;
        Debug.Log("Turn Complete. Preparing next cycle...");

        yield return new WaitForSeconds(1.5f);

        Debug.Log($"Turn {currentTurn} Complete.");

        if (currentTurn >= 12)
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

            // 2. Add Power to Score (The primary Karma)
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

                // --- 2. THE LAW OF CAPACITY (Drawing Cards) ---
                if (handPanel != null && CardDatabase.Instance != null)
                {
                    if (currentTurn == 1)
                    {
                        // The Initial Download: Fill the starting hand to 5 cards (like the reference video)
                        while (handPanel.childCount < 5)
                        {
                            CardDatabase.Instance.DrawCard();
                        }
                    }
                    else
                    {
                        // Subsequent Turns: The scroll dictates we draw +1 card
                        // We enforce the buffer limit so it never exceeds 6.
                        if (handPanel.childCount < 6)
                        {
                            CardDatabase.Instance.DrawCard();
                        }
                        else
                        {
                            Debug.Log("Buffer Full: Hand already contains 6 cards. No new card drawn.");
                        }
                    }
                }
                // ----------------------------------------------

                UpdateManaUI(0, currentTurn);
            }
        }
        else if (msg.action == "opponentReady")
        {
            OpponentReadyPayload data = JsonUtility.FromJson<OpponentReadyPayload>(msg.payload);
            string myId = isServer ? "P1" : "P2";

            Transform targetPanel = (data.opponentId == myId) ? myPlayArea : opponentPanel;

            for (int i = 0; i < data.count; i++)
            {
                // 1. Spawn the card in the void first (No parent specified yet)
                GameObject card = Instantiate(cardPrefab);

                // 2. Bind it to the Scroll View Content, preserving its true UI scale (The 'false' is the magic key)
                card.transform.SetParent(targetPanel, false);

                // 3. Mask its true nature
                card.GetComponent<CardDisplay>().SetFaceDown(true);
            }

            if (data.opponentId == myId && PlayerManager.LocalPlayer != null)
            {
                PlayerManager.LocalPlayer.RemoveSelectedCardsFromHand();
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
            // Simple check: Is P1 "Me" or "Opponent"? 
            // For now, let's just show raw P1/P2 scores. You can refine "My/Opponent" logic later.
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
        // Don't spawn for yourself, only for opponent
        // We assume P1Connection is always Player 1.

        for (int i = 0; i < count; i++)
        {
            GameObject newCard = Instantiate(cardPrefab, opponentPanel);
            CardDisplay display = newCard.GetComponent<CardDisplay>();

            // Set Face Down
            display.SetFaceDown(true);

            // Map it so we can find it later! 
            // Note: Since we don't know the ID yet, we might need a smarter mapping.
            // For this assignment, let's assume the cards are revealed in order of spawning.
            // We'll store them in a list or simply map by "PlayerID_Index".
            // Hack for simplicity: Let's name the object properly.

            // Ideally: The server sends the ID even if hidden, or we reveal by Index.
            // Let's rely on the RevealPayload sending the REAL ID later.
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
                display.SetFaceDown(false); // The Revelation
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
        currentTurn++; // Turn 0 becomes 1, Turn 1 becomes 2, etc.
        p1Ready = false;
        p2Ready = false;

        // Reset the Clock and unlock the State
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