using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class CardDatabase : MonoBehaviour
{
    public static CardDatabase Instance;
    public List<CardData> allCards = new List<CardData>();

    [Header("References")]
    public GameObject cardPrefab;
    public Transform handPanel;

    void Awake()
    {
        Instance = this;
        LoadCards();
    }

    void LoadCards()
    {
        string filePath = Path.Combine(Application.streamingAssetsPath, "cards.json");

        if (File.Exists(filePath))
        {
            string json = File.ReadAllText(filePath);
            // We use a wrapper because Unity JsonUtility cannot read top-level arrays
            CardList loadedData = JsonUtility.FromJson<CardList>(json);
            allCards = loadedData.cards;
            Debug.Log("Loaded " + allCards.Count + " cards from Scripture.");
        }
        else
        {
            Debug.LogError("The Holy Scripture (cards.json) is missing!");
        }
    }

    //[cite_start]// Temporary Test: Spawn 3 random cards (Starting Hand [cite: 17])
    void Start()
    {
        DrawCard();
        DrawCard();
        DrawCard();
    }

    public void DrawCard()
    {
        if (allCards.Count == 0) return;

        // Pick a random card logic
        CardData randomCard = allCards[Random.Range(0, allCards.Count)];

        // Manifest it (Instantiate)
        GameObject newCard = Instantiate(cardPrefab, handPanel);
        newCard.GetComponent<CardDisplay>().Setup(randomCard);
    }
}