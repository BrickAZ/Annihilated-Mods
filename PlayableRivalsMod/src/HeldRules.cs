namespace PlayableRivals;

internal static class HeldRules
{
    internal static int SplitCost(int maxHp)=>(int)Math.Ceiling(Math.Max(0,maxHp)*.20m);
    internal static int PieceHp(int maxHp)=>Math.Max(1,(int)Math.Ceiling(Math.Max(0,maxHp)*.05m));
    internal static int ConsumeStrength(int level)=>2+Math.Max(1,level)/5;
    internal static int ActivationHeal(int level)=>6+(int)Math.Ceiling(Math.Max(1,level)*.6m);
    internal static int ActivationFocus(int level)=>3+Math.Max(1,level)/5;
    internal static int ActivationStrength(int level)=>1+Math.Max(1,level)/10;
    internal static int IncomingDamage(int postMitigationDamage,bool predation,bool enemyDirect)=>
        predation&&enemyDirect?(int)Math.Ceiling(Math.Max(0,postMitigationDamage)*1.5m):Math.Max(0,postMitigationDamage);
    internal static bool CanToggle(int round,int lastToggleRound,bool predation,int openedEnemyPhaseSerial,int completedEnemyPhaseSerial)=>
        round>0&&round>lastToggleRound&&(!predation||completedEnemyPhaseSerial>openedEnemyPhaseSerial);
    internal static int RecoveryDue(int cost,int lifestealTotal,int recoveryScheduled,bool consume,bool predationAtKill,int maxHpAtKill)
    {
        int budget=Math.Min(Math.Max(0,cost),Math.Max(0,lifestealTotal)+(consume?(int)Math.Ceiling(Math.Max(0,cost)*.75m):0));
        if(consume&&predationAtKill)budget+=(int)Math.Ceiling(Math.Max(0,maxHpAtKill)*.1m);
        return Math.Max(0,budget-Math.Max(0,recoveryScheduled));
    }
}
