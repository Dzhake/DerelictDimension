namespace DerelictDimension.ECS.Editor.HistoryModule;

public abstract class HistoryCommand
{
    public abstract void Do();
    public abstract void Undo();
}
