using Monod.InputModule;
using Monod.TimeModule;

namespace DerelictDimension.ECS.Editor.HistoryModule;

public static class HistoryInput
{
    public static float DefaultDelay = 0.5f;
    public static float CurrentDelay = DefaultDelay;
    public static float TimeUntilTrigger;

    public static void Update()
    {
        if (EcsMain.CurrentStores == EcsStores.Editor)
        {
            if (Input.IsCtrlDown() && Input.KeyDown(Key.Z))
            {
                if (TimeUntilTrigger <= 0)
                {
                    Trigger();
                }

                TimeUntilTrigger -= Time.RawDeltaTime;
            }
            else
            {
                Reset();
            }
        }
    }

    private static void Reset()
    {
        TimeUntilTrigger = 0;
        CurrentDelay = DefaultDelay;
    }

    private static void Trigger()
    {
        if (Input.IsShiftDown()) History.Redo();
        else History.Undo();

        TimeUntilTrigger = CurrentDelay;
        CurrentDelay = float.Max(CurrentDelay - 0.1f, 0.1f);
    }
}
