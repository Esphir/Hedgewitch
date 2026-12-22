namespace RitualGridSystem
{
    public interface IColumnRewardProvider
    {
        ColumnReward GetCompletionReward(ColumnLine column);
    }
}