namespace BossFight.Boss
{
    /// <summary>
    /// 可替換的選招（T37）：掛在 Boss 根物件上、接到 BossController 的 moveSelector 欄位後，ChooseMove 狀態每幀交給它決定。
    /// 沒接時 BossController 照舊用 F3 指定 → 開場序列 → 距離、冷卻、權重（大樹守衛）。
    /// 有接時 F3 指定仍然優先；其餘時間（收刀、走位、喘息這些不是招式的動作）都由選擇器自己處理，一招結束後也不等階段的出招間隔。
    /// </summary>
    public interface IBossMoveSelector
    {
        /// <summary>
        /// ChooseMove 狀態每幀呼叫（BossController 不另外轉向或走位）。
        /// 回傳 true 時出 move（MoveChoiceSource.Stance）；candidateCount 是這次抽選的候選數（Debug 面板顯示）。
        /// </summary>
        bool TryChoose(float dt, float distance, out BossMove move, out int candidateCount);

        /// <summary>這一招的破綻實際要幾秒（破綻中每幀問）；full 是招式自己的破綻時間。預設照招式的。</summary>
        float Recovery(BossMove move, float full) => full;

        /// <summary>進入破綻時就選好要接的下一招；沒有接招（或選擇器不在破綻時決定）是 null。</summary>
        BossMove ChainedMove => null;
    }
}
