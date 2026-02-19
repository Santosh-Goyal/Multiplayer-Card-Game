using Mirror;
using UnityEngine;
using System.Collections.Generic;

public class PlayerManager : NetworkBehaviour
{
    // Singleton for the Local Player only
    public static PlayerManager LocalPlayer;

    public List<int> mySelectedCardIds = new List<int>();

    public override void OnStartServer()
    {
        base.OnStartServer();
        // Register myself with the Game God (Manager)
        GameManager.Instance.RegisterPlayer(connectionToClient);
    }

    public override void OnStartLocalPlayer()
    {
        // This runs ONLY for the person sitting at the computer
        LocalPlayer = this;
        Debug.Log("I am the Local Player.");
    }

    // Called by CardDisplay
    // Inside PlayerManager.cs

    public bool OnCardToggled(int cardId, bool isSelected)
    {
        if (!isLocalPlayer) return false;

        // 1. Calculate Current Cost of selected cards
        int currentCost = CalculateTotalCost();
        //foreach (int id in mySelectedCardIds)
        //{
        //    CardData c = CardDatabase.Instance.allCards.Find(x => x.id == id);
        //    if (c != null) currentCost += c.cost;
        //}

        // 2. Check the New Card's Cost
        CardData newCard = CardDatabase.Instance.allCards.Find(x => x.id == cardId);

        // 3. The Validation Logic
        int maxMana = GameManager.Instance.currentTurn; 
        if (isSelected)
        {
            // Trying to Select
            if (currentCost + newCard.cost <= maxMana)
            {
                if (!mySelectedCardIds.Contains(cardId)) mySelectedCardIds.Add(cardId);
                Debug.Log($"Selected {newCard.name}. Mana Used: {currentCost + newCard.cost}/{maxMana}");
                GameManager.Instance.UpdateManaUI(currentCost + newCard.cost, maxMana);
                return true; // ALLOWED
            }
            else
            {
                Debug.LogWarning($"Rejected: {newCard.name} costs {newCard.cost}, but you have {maxMana - currentCost} mana left.");
                return false;
            }
        }
        else
        {
            // Deselecting is always allowed
            if (mySelectedCardIds.Contains(cardId)) mySelectedCardIds.Remove(cardId);
            GameManager.Instance.UpdateManaUI(CalculateTotalCost(), maxMana);
            return true;
        }
    }

    int CalculateTotalCost()
    {
        int cost = 0;
        foreach (int id in mySelectedCardIds)
        {
            CardData c = CardDatabase.Instance.allCards.Find(x => x.id == id);
            if (c != null) cost += c.cost;
        }
        return cost;
    }

    // Link this to your "End Turn" UI Button
    public void OnEndTurnButton()
    {
        if (!isLocalPlayer) return;
        Debug.Log("2. Player Logic Triggered. Preparing JSON...");
        // 1. Create the Payload
        FoldPayload payload = new FoldPayload { cardIds = new List<int>(mySelectedCardIds) };

        // 2. Wrap in GameMessage
        GameMessage msg = new GameMessage
        {
            action = "fold",
            payload = JsonUtility.ToJson(payload)
        };

        // 3. Send JSON to Server
        string json = JsonUtility.ToJson(msg);
        Debug.Log("3. Sending Command to Server: " + json);
        CmdSendJSON(json);

        Debug.Log("Sent FOLD to server: " + json);

        // Clear local selection visually (Optional)
        mySelectedCardIds.Clear();
    }

    // --- KEEP YOUR EXISTING COMMANDS/RPCS BELOW ---
    [Command]
    public void CmdSendJSON(string json)
    {
        Debug.Log("4. Command Reached Server! JSON: " + json);
        if (GameManager.Instance != null)
            GameManager.Instance.HandleServerAction(connectionToClient, JsonUtility.FromJson<GameMessage>(json));
        else
            Debug.LogError("CRITICAL: Game Manager Instance is NULL on Server!");
    }

    [ClientRpc]
    public void RpcReceiveJSON(string json)
    {
        if (GameManager.Instance != null)
            GameManager.Instance.HandleClientAction(JsonUtility.FromJson<GameMessage>(json));
    }

    public void RemoveSelectedCardsFromHand()
    {
        // 1. Locate the physical quiver (Hand Panel)
        Transform hand = GameManager.Instance.handPanel;
        if (hand == null) return;

        // 2. Scan the hand for deployed weapons
        foreach (Transform child in hand)
        {
            CardDisplay card = child.GetComponent<CardDisplay>();

            // If this card's ID is in our "selected" list, vaporize its physical form from the hand
            if (card != null && mySelectedCardIds.Contains(card.myData.id))
            {
                Destroy(child.gameObject);
            }
        }

        // 3. Clear the mental cache for the next turn
        mySelectedCardIds.Clear();
    }
}