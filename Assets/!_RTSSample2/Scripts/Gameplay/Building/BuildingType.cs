    public enum BuildingType
    {
        // ===== Industrial =====
        Factory = 0,        // Industrial Power
        Farm = 1,           // Food
        OilWell = 2,        // Oil (only on oil provinces)

        // ===== Infrastructure =====
        Infrastructure = 3, // Road / Rail 
        Port = 4,           // Naval logistics + trade
        Airbase = 5,        // Aircraft capacity

        // ===== Military =====
        Barracks = 6,       // Recruitment + training

        // ===== Defense =====
        Fortification = 7,  // Ground defense (bunker/trench)
        AntiAir = 8,        // Air defense

        Count = 9
    }