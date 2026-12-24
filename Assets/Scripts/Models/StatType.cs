namespace ElementalBlacksmithStory.Data
{
    public enum StatType
    {
        HP, //체력 (단, 0이 되더라도 던전 내에서 회복함-대신 시간이 소모됨)
        DEF, //방어력
        ATK, //공격력
        MAG, //마력
        ATS, //공격속도
        SPD, //이동속도(던전을 빨리 이동할 수 있음)
        ACC, //명중
        AGI, //회피
        CRI, //크확
        CRID, //크뎀
        FlameRES, //화염내성
        FrostRES, //냉기내성
        VoltRES, //전기내성
        WindRES, //바람내성
        EarthRES, //대지내성
        HolyRES, //신성내성
        DarkRES, //어둠내성
        SELLBONUS, //판매 보너스
        GOLDBONUS, //골드 보너스
    }
    [System.Serializable]
    public struct BaseStat
    {
        public StatType StatType;
        public float Value;
    }
}