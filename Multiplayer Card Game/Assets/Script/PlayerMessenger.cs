using Mirror;
using UnityEngine;

public class PlayerMessenger : NetworkBehaviour
{

    // CLIENT calls this to talk to SERVER
    [Command]
    public void CmdSendJSON(string jsonString)
    {
        // Deserialize to find out WHAT action this is
        GameMessage msg = JsonUtility.FromJson<GameMessage>(jsonString);
        GameManager.Instance.HandleServerAction(connectionToClient, msg);
    }

    // SERVER calls this to talk to CLIENT
    [ClientRpc]
    public void RpcReceiveJSON(string jsonString)
    {
        GameMessage msg = JsonUtility.FromJson<GameMessage>(jsonString);
        GameManager.Instance.HandleClientAction(msg);
    }
}