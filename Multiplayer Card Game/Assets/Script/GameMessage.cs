using System;
using System.Collections.Generic;

[Serializable]
public class GameMessage
{
    public string action;
    public string payload;
}

[Serializable]
public class FoldPayload
{
    public List<int> cardIds;
}

[Serializable]
public class RevealPayload
{
    public string playerId;
    public int cardId;
}

[Serializable]
public class ScorePayload
{
    public int p1Score;
    public int p2Score;
}

[System.Serializable]
public class OpponentReadyPayload
{
    public int count;
    public string opponentId;
}