using System;
using System.Collections.Generic;
using System.Linq;

namespace V3Studio
{
    internal sealed partial class GameData
    {
        // Only replace existing party positions. Do not alter dungeon initialization or party count.
        internal bool SameCharacterData(int at,int other)
        {
            for(int i=0;i<Stride;i++)if(Data[at+i]!=Data[other+i])return false;
            return true;
        }
        internal bool CanAssign=>!Live && Party().Any() && Party().All(p=>Master(p)!=p && SameCharacterData(p,Master(p)));
        internal void SetParty(int[] choices)
        {
            Check(CanAssign,Locale.T("队员和角色库不完全一致，请先在游戏的据点中重新编队并保存。"));
            int[] team=Party().ToArray();
            var valid=new HashSet<int>(Graduates());
            Check(choices!=null && choices.Length==team.Length && choices.All(valid.Contains),Locale.T("只能用已育成角色替换现有队员。"));
            Check(choices.Select(p=>Catalog.People[N(p)].Index).Distinct().Count()==choices.Length,Locale.T("同一人物只能选择一个育成栏位上场。"));
            for(int j=0;j<team.Length;j++)Buffer.BlockCopy(Data,choices[j],Data,team[j],Stride);
        }
        internal int StockForRecipe(int id)
        {
            var item=Catalog.Items[id];
            return item.Kind==6?CountItem(id):Entries(item.Kind).Count(e=>e.Id==id && !e.Used && e.Owner==-1);
        }
        internal void SupplyRecipe(int id,int count,bool includeGold)
        {
            Check(!Live,Locale.T("备齐配方只能在离线模式使用。"));
            Check(Catalog.Items.TryGetValue(id,out var equip) && equip.Craftable,Locale.T("这件装备没有可用的配方。"));
            Range(count,1,4,Locale.T("制作份数"));
            foreach(var component in equip.Ingredients().GroupBy(kv=>kv.Key))
            {
                int key=component.Key, need=component.Sum(pair=>pair.Value)*count;
                int owned=StockForRecipe(key);
                if(owned>=need)continue;
                if(Catalog.Items[key].Kind==6)SetMaterial(key,need);
                else
                {
                    int remaining=need-owned;
                    while(remaining>0)
                    {
                        int add=Math.Min(remaining,4);AddEquipment(key,add);remaining-=add;
                    }
                }
            }
            if(includeGold && N(Gold)<equip.CraftPrice*count)SetGold(equip.CraftPrice*count);
        }
        // The game has ten backing records. Only state 1 counts toward the five-card hand.
        // State 2 is reserved by the game. Never reclaim a nonempty or unknown record.
        internal const int HandSlots=10, HandLimit=5, HandStates=Hand+4*HandSlots, HandEnd=HandStates+4*HandSlots;
        // Only the editor's synthetic live snapshot uses this extra range.
        // A suspended file ends its hand at HandEnd. Never touch the following bytes on disk.
        internal const int LiveEffects=HandEnd, LiveHandEnd=LiveEffects+4*HandSlots;
        internal int HandEffect(int slot)=>Live?N(LiveEffects+4*Range(slot,0,HandSlots-1,Locale.T("手牌效果"))):HandId(slot);
        internal bool EffectMismatch(int slot)=>Live && HandState(slot)==1 && HandId(slot)!=HandEffect(slot);
        internal int HandId(int slot)=>N(Hand+4*Range(slot,0,HandSlots-1,Locale.T("手牌位置")));
        internal int HandState(int slot)=>N(HandStates+4*Range(slot,0,HandSlots-1,Locale.T("手牌位置")));
        internal static bool ValidCard(int id,int state)=>
            state==0?id==-1:(state==1 || state==2) && id>=0 && id<Catalog.BoardCards.Length;
        internal bool ResolvingDraw=>Live && HasBoard && Enumerable.Range(0,HandSlots).Count(i=>HandState(i)==1)>HandLimit;
        internal bool ValidHand
        {
            get
            {
                if(!HasBoard)return false;
                int count=0;
                for(int i=0;i<HandSlots;i++)
                {
                    int state=HandState(i);
                    if(!ValidCard(HandId(i),state) || !ValidCard(HandEffect(i),state)
                        || (state!=1 && HandId(i)!=HandEffect(i)))return false;
                    if(state==1 && ++count>HandLimit)return false;
                }
                return true;
            }
        }
        internal IEnumerable<int> OccupiedHand()
        {
            if(!ValidHand)yield break;
            for(int i=0;i<HandSlots;i++)if(HandState(i)==1)yield return i;
        }
        internal int NextHandSlot
        {
            get
            {
                if(!ValidHand || OccupiedHand().Count()>=HandLimit)return -1;
                for(int i=0;i<HandSlots;i++)if(HandState(i)==0)return i;
                return -1;
            }
        }
        internal void AddHand(int id)
        {
            Check(ValidHand,Locale.T("手牌尚未就绪。请停在掷骰菜单后重新读取。"));
            Range(id,0,Catalog.BoardCards.Length-1,Locale.T("手牌"));
            int slot=NextHandSlot;
            Check(slot>=0,Locale.T("当前没有可用空位。最多持有 5 张手牌，满手时可直接换牌。"));
            Put(Hand+4*slot,id);
            Put(HandStates+4*slot,1);
            if(Live)Put(LiveEffects+4*slot,id);
        }
        internal void ChangeHand(int slot,int id)
        {
            Check(OccupiedHand().Contains(slot),Locale.T("请选择可替换的手牌。"));
            Put(Hand+4*slot,Range(id,0,Catalog.BoardCards.Length-1,Locale.T("手牌")));
            if(Live)Put(LiveEffects+4*slot,id);
        }
        internal void RepairHand()
        {
            Check(Live && ValidHand,Locale.T("请先读取正在育成的手牌。"));
            foreach(int slot in OccupiedHand().Where(EffectMismatch).ToArray())
                ChangeHand(slot,HandId(slot));
        }
        // Use the same first-empty rule for drafts, previews and direct API calls.
        internal bool AllowsHandChange(GameData next,int slot)
        {
            if(!ValidHand || !next.ValidHand || next.HandState(slot)!=1 || next.EffectMismatch(slot))return false;
            if(HandState(slot)==1)return true;
            if(HandState(slot)!=0)return false;
            for(int i=0;i<slot;i++)if(HandState(i)==0 && next.HandState(i)!=1)return false;
            return true;
        }
        internal static string[] Sets=>new[]{Locale.T("长刀  ·  主攻臂力"),Locale.T("黑客枪  ·  主攻智力"),Locale.T("长杖  ·  主攻耐力"),Locale.T("盾牌  ·  主攻体力")};
        internal static int[] GearSet(int index)=>new[]{1020+20*Range(index,0,3,Locale.T("装备套装")),1120,1140,1160,1180};
        internal void EquipSet(int at,int index,bool addMissing)
        {
            Check(!Live && Graduates().Contains(at),Locale.T("仅能给离线存档中的已育成角色配装。"));
            var ids=GearSet(index);
            for(int kind=1;kind<=5;kind++)
            {
                int id=ids[kind-1],pos=at+16+(kind-1)*8;
                if(N(pos+4)==id)
                {
                    Check(Entries(kind).Any(e=>e.Serial==N(pos)&&e.Id==id&&e.Owner==((N(at)<<16)|N(at+12))&&e.Used),
                        Locale.T("原装备的归属不一致，已停止。"));
                    continue;
                }
                var item=Entries(kind).FirstOrDefault(e=>e.Id==id&&!e.Used&&e.Owner==-1);
                if(item==null)
                {
                    Check(addMissing,Locale.T("没有空闲的")+Catalog.ItemName(id)+Locale.T("，操作已取消。"));
                    AddEquipment(id,1);
                    item=Entries(kind).Last();
                }
                Equip(at,kind,item.Serial);
            }
        }
        internal int[] NextSkillCost(int p)
        {
            var total=new int[3];
            foreach(int id in Skills(p))
            {
                if(id==0 || !Catalog.SkillById.TryGetValue(id,out var s))continue;
                for(int j=0;j<3;j++)total[j]+=s.Price(j,Catalog.SkillLevel(id),10);
            }
            return total;
        }
    }
}