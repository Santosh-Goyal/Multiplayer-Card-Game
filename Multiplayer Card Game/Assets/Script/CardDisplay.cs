using UnityEngine;
using UnityEngine.UI;

public class CardDisplay : MonoBehaviour
{
    public Text nameText;
    public Text costText;
    public Text powerText;
    public Image backgroundImage;

    public CardData myData;
    public bool isSelected = false;
    public GameObject cardBackObj;

    public void SetFaceDown(bool isFaceDown)
    {
        if (cardBackObj) cardBackObj.SetActive(isFaceDown);
        // Disable text if face down to prevent cheating!
        nameText.gameObject.SetActive(!isFaceDown);
        costText.gameObject.SetActive(!isFaceDown);
        powerText.gameObject.SetActive(!isFaceDown);
    }

    public void Setup(CardData data)
    {
        myData = data;
        nameText.text = data.name;
        costText.text = data.cost.ToString();
        powerText.text = data.power.ToString();
    }

    // Link this to the Button Component on the Card Prefab
    public void OnClick()
    {
        // 1. Ask the Logic: "Can I toggle this?"
        // We propose the NEW state (!isSelected)
        bool allowed = PlayerManager.LocalPlayer.OnCardToggled(myData.id, !isSelected);

        // 2. Only update visuals if allowed
        if (allowed)
        {
            isSelected = !isSelected; // Flip state
            UpdateVisuals();
        }
        else
        {
            // Optional: Shake the card or flash red to show "Cannot Afford"
            Debug.Log("Cannot select this card (Not enough Mana)");
        }
    }

    void UpdateVisuals()
    {
        float yOffset = isSelected ? 30f : 0f;
        transform.localPosition = new Vector3(transform.localPosition.x, yOffset, 0);
        if (backgroundImage) backgroundImage.color = isSelected ? Color.yellow : Color.white;
    }

    void ToggleSelection()
    {
        isSelected = !isSelected;

        // Visual Feedback: Move up if selected, down if not
        float yOffset = isSelected ? 30f : 0f;
        transform.localPosition = new Vector3(transform.localPosition.x, yOffset, 0);

        // Change color (optional)
        if (backgroundImage) backgroundImage.color = isSelected ? Color.yellow : Color.white;

        Debug.Log($"Card {myData.name} selected: {isSelected}");

        // Update the Local Player's list (We will create this link next)
        PlayerManager.LocalPlayer.OnCardToggled(myData.id, isSelected);
    }
}