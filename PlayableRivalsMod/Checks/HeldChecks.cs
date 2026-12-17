using PlayableRivals;
internal static class HeldChecks
{
    public static void Run()
    {
        int count=0;void Check(bool ok,string name){count++;if(!ok)throw new Exception("Held: "+name);}
        Check(RivalRules.FromPartner("priest")==Rival.Held,"priest role");
        Check(RivalRules.GetStats(Rival.Held,1)==new Stats(41,5,3,3,2),"level 1");
        Check(RivalRules.GetStats(Rival.Held,20)==new Stats(160,25,18,20,14),"level 20");
        Check(RivalRules.GetStats(Rival.Held,40)==new Stats(286,46,34,38,26),"level 40");
        Check(RivalRules.FormFor(Rival.Held,1,0,false)==Card.HeldSword,"weapon");
        Check(RivalRules.Skills(Rival.Held).Length==4,"four active entries");
        Check((int)Card.HeldSword==-7151&&(int)Card.HeldPredation==-7155,"stable ids");
        Check(HeldRules.SplitCost(201)==41&&HeldRules.PieceHp(201)==11,"ceil HP payment and unit HP");
        Check(HeldRules.ConsumeStrength(20)==6,"consume strength");
        Check(HeldRules.ActivationHeal(20)==18&&HeldRules.ActivationFocus(20)==7&&HeldRules.ActivationStrength(20)==3,"activation 20");
        Check(HeldRules.ActivationHeal(40)==30&&HeldRules.ActivationFocus(40)==11&&HeldRules.ActivationStrength(40)==5,"activation 40");
        Check(RivalRules.CanUse(Card.HeldEating,1,1,0,true,false),"eating available immediately");
        Check(RivalRules.CanUse(Card.HeldEating,1,1,1,true,false)&&RivalRules.CanUse(Card.HeldEating,1,2,1,true,false),"eating repeatable with no cooldown");
        Check(RivalRules.CanUse(Card.HeldSplit,1,1,0,true,false)&&!RivalRules.CanUse(Card.HeldSplit,1,1,1,true,false)&&!RivalRules.CanUse(Card.HeldSplit,1,2,1,true,false)&&RivalRules.CanUse(Card.HeldSplit,1,3,1,true,false),"split skips the following round only");
        foreach(var card in new[]{Card.HeldActivation})
        {Check(RivalRules.CanUse(card,1,1,0,true,false),"opening "+card);Check(!RivalRules.CanUse(card,1,4,1,true,false)&&RivalRules.CanUse(card,1,5,1,true,false),"cooldown "+card);}
        Check(RivalRules.GetSkill(Card.HeldPredation).Free,"free stance");
        Check(HeldRules.IncomingDamage(20,true,true)==30&&HeldRules.IncomingDamage(1,true,true)==2&&HeldRules.IncomingDamage(0,true,true)==0,"final rounding");
        Check(HeldRules.IncomingDamage(40,true,false)==40&&HeldRules.IncomingDamage(20,false,true)==20,"payment/dot/normal excluded");
        Check(HeldRules.CanToggle(1,0,false,0,0),"open stance");
        Check(!HeldRules.CanToggle(1,1,true,0,0)&&!HeldRules.CanToggle(2,1,true,4,4),"same round and phase lock");
        Check(HeldRules.CanToggle(2,1,true,4,5),"can close following enemy phase");
        Check(HeldRules.RecoveryDue(40,0,0,true,false,200)==30,"plain consume");
        Check(HeldRules.RecoveryDue(40,0,0,true,true,200)==50,"bonus outside cost cap");
        Check(HeldRules.RecoveryDue(40,10,0,true,false,200)==40&&HeldRules.RecoveryDue(40,10,0,true,true,200)==60,"lifesteal merged");
        Check(HeldRules.RecoveryDue(40,0,0,true,true,240)==54,"max HP at kill");
        Check(HeldRules.RecoveryDue(40,18,8,true,false,200)==32&&HeldRules.RecoveryDue(40,18,8,true,true,200)==52,"only unscheduled reward");
        Check(HeldRules.RecoveryDue(40,18,8,false,false,200)==10,"nonlethal lifesteal");
        Check(HeldRules.RecoveryDue(40,100,60,true,true,200)==0,"no repeat or overflow repayment");
        Console.WriteLine($"Held rules checks passed: {count}");
    }
}
