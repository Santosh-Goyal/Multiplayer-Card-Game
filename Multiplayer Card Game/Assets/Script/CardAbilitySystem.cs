using UnityEngine;

public interface ICardAbility { void Execute(int value, bool isMyCard); }

public static class AbilityFactory
{
    public static ICardAbility GetAbility(string type)
    {
        switch (type)
        {
            case "GainPoints": return new GainPointsAbility();
            case "StealPoints": return new StealPointsAbility();
            case "DoublePower": return new DoublePowerAbility();
            case "DrawExtraCard": return new DrawExtraCardAbility();
            case "DiscardOpponentRandomCard": return new EMPAbility();
            case "DestroyOpponentCardInPlay": return new LaserStrikeAbility();
            default: return new NoAbility();
        }
    }
}

public class GainPointsAbility : ICardAbility
{
    public void Execute(int value, bool isMyCard)
    {
        if (isMyCard) GameManager.Instance.p1Score += value;
        else GameManager.Instance.p2Score += value;
    }
}

public class StealPointsAbility : ICardAbility
{
    public void Execute(int value, bool isMyCard)
    {
        if (isMyCard) { GameManager.Instance.p1Score += value; GameManager.Instance.p2Score -= value; }
        else { GameManager.Instance.p2Score += value; GameManager.Instance.p1Score -= value; }
    }
}

public class DoublePowerAbility : ICardAbility
{
    public void Execute(int value, bool isMyCard) { /* Calculated directly in ProcessCardReveal */ }
}

public class DrawExtraCardAbility : ICardAbility
{
    public void Execute(int value, bool isMyCard)
    {
        // Only the host executing this logic can tell the database to draw
        if (CardDatabase.Instance != null && isMyCard) CardDatabase.Instance.DrawCard();
    }
}

public class EMPAbility : ICardAbility
{
    public void Execute(int value, bool isMyCard) { Debug.Log("EMP Fired: Opponent loses a random unplayed card! (Logic logged)"); }
}

public class LaserStrikeAbility : ICardAbility
{
    public void Execute(int value, bool isMyCard) { Debug.Log("Laser Strike Fired: Target card vaporized! (Logic logged)"); }
}

public class NoAbility : ICardAbility { public void Execute(int value, bool isMyCard) { } }