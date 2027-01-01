namespace SpaceFrontier.Stations;

/// <summary>Human-readable overview of built modules and what each unlocks.</summary>
public static class StationModuleInfo
{
    public static string Unlocks(ModuleType type) => type switch
    {
        ModuleType.CommandCenter => "Stationsverwaltung, Rollen & Berechtigungen, Missionen",
        ModuleType.Hangar => "Andockplätze, Schiffsunterbringung & Schiffsreparatur",
        ModuleType.Shipyard => "Schiffsbau (Jäger, Korvette, Fregatte, Zerstörer ...)",
        ModuleType.Habitat => "Crew-Wohnbereich & Besatzungskapazität",
        ModuleType.PowerPlant => "Energieversorgung (+75 E/min) für alle Module",
        ModuleType.ResearchCenter => "Forschung & Technologien (Forschungsdaten)",
        ModuleType.Storage => "Lagerkapazität für gemeinsame Ressourcen",
        ModuleType.Refinery => "Ressourcenproduktion (+60 Legierung, +25 Treibstoff/min)",
        ModuleType.TradeCenter => "Handel mit NPC-Fraktionen & Marktzugang",
        ModuleType.WeaponPlatform => "Stationsverteidigung (automatisches Abwehrfeuer)",
        ModuleType.ShieldGenerator => "Stationsschilde (+350 Schildkapazität)",
        _ => "-"
    };

    public static string Details(ModuleType type)
    {
        var def = StationModules.Catalog[type];
        string prod = def.ProductionPerMinute.Alloy + def.ProductionPerMinute.Crystal +
                      def.ProductionPerMinute.Fuel + def.ProductionPerMinute.ResearchData +
                      def.ProductionPerMinute.EnergyCells > 0
            ? $"Produktion/min: {def.ProductionPerMinute}"
            : "Produktion/min: -";
        return $"{def.DisplayName} · Stufe max. {def.MaxLevel}\n" +
               $"Kosten: {def.BuildCost}\n" +
               $"Energie: +{def.EnergyOutput:0} / -{def.EnergyDemand:0}\n" +
               $"{prod}\n" +
               $"Hülle +{def.HullBonus} · Schild +{def.ShieldBonus}\n" +
               $"Schaltet frei: {Unlocks(type)}";
    }
}
