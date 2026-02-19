using System;
using System.Collections.Generic;

[Serializable]
public class CardList { public List<CardData> cards; }

[Serializable]
public class CardData
{
    public int id;
    public string name;
    public int cost;
    public int power;
    public AbilityData ability;
}

[Serializable]
public class AbilityData
{
    public string type;
    public int value;
}