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

    void Start()
    {
        DrawCard();
        DrawCard();
        DrawCard();
    }

    public void DrawCard()
    {
        if (allCards.Count == 0) return;

        CardData randomCard = allCards[Random.Range(0, allCards.Count)];
        GameObject newCard = Instantiate(cardPrefab, handPanel);
        newCard.GetComponent<CardDisplay>().Setup(randomCard);
    }
}