// Region reward tickets (TECH_PLAN_KO.md 4). Pure: the same function serves the kernel (practice runs) and, later, the server's
// settlement check. A ticket is the table of chances, not the drop: the server rolls items and rares with its own secret seed
// (step 5). Branch regions: fork base x branch rule (items 0.25 x itemMult, rare-given-item 0.08 x rareMult, 4 rolls).
// Common regions: the region card's own table. Run-ordinal factors (회차 계수) are the server's and are not applied here.
// XP and gold are whole numbers (Math.round of base x multiplier: 1100 x 0.4 = 440.00000000000006 -> 440), so the kernel
// display, the server check and the HUD see the same integers. The chances (itemP, rareP) stay real numbers.
import type {ChapterDef,Choice,RegionId} from './chapter-types';

export type RewardTicket={region:RegionId;choice:Choice|null;xp:number;gold:number;rolls:number;itemP:number;rareP:number};

export function regionReward(def:ChapterDef,region:RegionId):RewardTicket{
 const r=def.regions.find(x=>x.id===region);if(!r)throw Error('Unknown chapter region '+region);
 if('fromBranch' in r.reward){const fork=r.reward.fromBranch,f=def.forks.find(x=>x.id===fork),rule=def.branchRules.find(b=>b.choice===r.choice);
  if(!f||!rule)throw Error('Branch region '+region+' has no fork or rule');
  return {region,choice:rule.choice,xp:Math.round(f.base.xp*rule.xpMult),gold:Math.round(f.base.gold*rule.goldMult),rolls:def.rewards.rollsPerBranch,
   itemP:def.rewards.itemP*rule.itemMult,rareP:def.rewards.rareGivenItemP*rule.rareMult};}
 const t=r.reward;return {region,choice:null,xp:Math.round(t.xp),gold:Math.round(t.gold),rolls:t.rolls,itemP:t.itemP,rareP:t.rareP};
}
// Closed forms (design data.json base_drop.draw): independent U < itemP then V < rareP per roll.
export const expectedItems=(t:RewardTicket)=>t.rolls*t.itemP;
export const expectedRares=(t:RewardTicket)=>t.rolls*t.itemP*t.rareP;
// P(at least one rare in this ticket) = 1 - (1 - itemP x rareP)^rolls.
export const rareAtLeastOne=(t:RewardTicket)=>1-Math.pow(1-t.itemP*t.rareP,t.rolls);
// The same over several tickets (a whole run): 1 - prod(1 - itemP x rareP)^rolls.
export function runRareAtLeastOne(tickets:ReadonlyArray<RewardTicket>){let none=1;for(const t of tickets)none*=Math.pow(1-t.itemP*t.rareP,t.rolls);return 1-none;}
