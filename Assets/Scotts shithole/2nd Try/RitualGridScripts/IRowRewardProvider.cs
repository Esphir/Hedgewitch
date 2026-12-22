namespace RitualGridSystem
{
    public interface IRowRewardProvider
    {
        RowReward GetCompletionReward(RowLine row);
    }
}