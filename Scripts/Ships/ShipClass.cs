namespace SpaceFrontier.Ships;

public enum ShipClass
{
    Fighter,
    Interceptor,
    Bomber,
    Corvette,
    Frigate,
    Destroyer,
    Cruiser,
    Battleship,
    Carrier,
    SupplyShip,
    ResearchShip,
    Transporter
}

public static class ShipClassNames
{
    public static string German(ShipClass c) => c switch
    {
        ShipClass.Fighter => "Jäger",
        ShipClass.Interceptor => "Abfangjäger",
        ShipClass.Bomber => "Bomber",
        ShipClass.Corvette => "Korvette",
        ShipClass.Frigate => "Fregatte",
        ShipClass.Destroyer => "Zerstörer",
        ShipClass.Cruiser => "Kreuzer",
        ShipClass.Battleship => "Schlachtschiff",
        ShipClass.Carrier => "Trägerschiff",
        ShipClass.SupplyShip => "Versorgungsschiff",
        ShipClass.ResearchShip => "Forschungsschiff",
        ShipClass.Transporter => "Transporter",
        _ => c.ToString()
    };
}
