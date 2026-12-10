// VrMenuPanel (trong prefab NET_Player sinh luc chay) -> TimeOfDayController trong scene Gameplay:
// hai ben khong gan Inspector cho nhau duoc nen di qua bus (KI-34)
public readonly struct TimeOfDayRequestedEvent : IEvent
{
    public TimeOfDay TimeOfDay { get; }

    public TimeOfDayRequestedEvent(TimeOfDay timeOfDay)
    {
        TimeOfDay = timeOfDay;
    }
}

// TimeOfDayController bao lai ngay khi nhan buoi moi (anh sang con dang chuyen dan) -> menu to sang nut dang chon
public readonly struct TimeOfDayChangedEvent : IEvent
{
    public TimeOfDay TimeOfDay { get; }

    public TimeOfDayChangedEvent(TimeOfDay timeOfDay)
    {
        TimeOfDay = timeOfDay;
    }
}
