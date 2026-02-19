using UnityEngine;

public class EndTurnButton : MonoBehaviour
{
    public void OnClick()
    {
        Debug.Log("1. Button Clicked!");
        if (PlayerManager.LocalPlayer != null)
        {
            PlayerManager.LocalPlayer.OnEndTurnButton();
        }
        else
        {
            Debug.LogError("Local Player not found! Start the game as Host/Client.");
        }
    }
}