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
            Check(CanAssign,"队员和角色库不完全一致，请先在游戏的据点中重新编队并保存。");
            int[] team=Party().ToArray();
            var valid=new HashSet<int>(Graduates());
            Check(choices!=null && choices.Length==team.Length && choices.All(valid.Contains),"只能用已育成角色替换现有队员。");
            Check(choices.Select(p=>Catalog.People[N(p)].Index).Distinct().Count()==choices.Length,"同一人物只能选择一个育成栏位上场。");
            for(int j=0;j<team.Length;j++)Buffer.BlockCopy(Data,choices[j],Data,team[j],Stride);
        }
        internal int StockForRecipe(int id)
        {
            var item=Catalog.Items[id];
            return item.Kind==6?CountItem(id):Entries(item.Kind).Count(e=>e.Id==id && !e.Used && e.Owner==-1);
        }
        internal void SupplyRecipe(int id,int count,bool includeGold)
        {
            Check(!Live,"备齐配方只能在离线模式使用。");
            Check(Catalog.Items.TryGetValue(id,out var equip) && equip.Craftable,"这件装备没有可用的配方。");
            Range(count,1,4,"制作份数");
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
        // Card replacement only. Keep occupancy markers and unused hand slots unchanged.
        internal bool ValidHand
        {
            get
            {
                if(!HasBoard)return false;
                for(int i=0;i<10;i++)
                {
                    int id=N(Hand+4*i),flag=N(Hand+40+4*i);
                    if(!((flag==0 && id==-1)||((flag==1 || flag==2) && id>=0 && id<Catalog.BoardCards.Length)))return false;
                }
                return true;
            }
        }
        internal IEnumerable<int> OccupiedHand()
        {
            if(!ValidHand)yield break;
            for(int i=0;i<10;i++)if(N(Hand+4*i)>=0 && N(Hand+40+4*i)==1)yield return i;
        }
        internal void ChangeHand(int slot,int id)
        {
            Check(OccupiedHand().Contains(slot),"只能替换快照中已有的手牌。");
            Put(Hand+4*slot,Range(id,0,Catalog.BoardCards.Length-1,"手牌"));
        }
        internal static readonly string[] Sets={"长刀  ·  主攻臂力","黑客枪  ·  主攻智力","长杖  ·  主攻耐力","盾牌  ·  主攻体力"};
        internal static int[] GearSet(int index)=>new[]{1020+20*Range(index,0,3,"装备套装"),1120,1140,1160,1180};
        internal void EquipSet(int at,int index,bool addMissing)
        {
            Check(!Live && Graduates().Contains(at),"仅能给离线存档中的已育成角色配装。");
            var ids=GearSet(index);
            for(int kind=1;kind<=5;kind++)
            {
                int id=ids[kind-1],pos=at+16+(kind-1)*8;
                if(N(pos+4)==id)
                {
                    Check(Entries(kind).Any(e=>e.Serial==N(pos)&&e.Id==id&&e.Owner==((N(at)<<16)|N(at+12))&&e.Used),
                        "原装备的归属不一致，已停止。");
                    continue;
                }
                var item=Entries(kind).FirstOrDefault(e=>e.Id==id&&!e.Used&&e.Owner==-1);
                if(item==null)
                {
                    Check(addMissing,"没有空闲的"+Catalog.ItemName(id)+"，操作已取消。");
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