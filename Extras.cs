using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static V3Studio.UiKit;
using static V3Studio.GameData;

namespace V3Studio
{
    public partial class Shell
    {
        private void ArrangeParty()
        {
            if(!Commit())return;
            Draw(true);
            var d=D;
            if(!d.CanAssign){Alert("当前编队无法替换","此功能要求离线模式，每个现有队员需与育成栏位完全一致。请先在游戏内的据点完成初始编队。");return;}
            var team=d.Party().ToArray();
            var candidates=d.Graduates().ToArray();
            var labels=candidates.Select(p=>d.Label(p)+"     "+Catalog.Ranks[d.N(p+8)]+"   ·   Lv."+d.N(p+4)).ToArray();
            var controls=new List<ComboBox>();
            var content=Col();
            var warning=Note("",Accent);
            var apply=ButtonFor("更新编队",()=>
            {
                var positions=controls.Select(c=>candidates[c.SelectedIndex]).ToArray();
                if(positions.Select(p=>Catalog.People[d.N(p)].Index).Distinct().Count()!=positions.Length)
                {
                    warning.Text="同一人物只能有一个栏位出战，请更换重复的队员。";return;
                }
                CloseModal();Modify("调整迷宫队伍",g=>g.SetParty(positions));
            },"primary");
            int i=0;
            foreach(var t in team)
            {
                int j=i++;
                var choose=Choose(labels,Array.IndexOf(candidates,d.Master(t)),"第 "+(j+1)+" 位队员");
                controls.Add(choose);
                var swap=ButtonFor("上移",()=>
                {
                    if(j==0)return;
                    int temp=controls[j-1].SelectedIndex;controls[j-1].SelectedIndex=choose.SelectedIndex;choose.SelectedIndex=temp;
                    warning.Text="";
                },"small");
                swap.IsEnabled=j!=0;
                content.Add(GridCols(new double[]{54,-1,69},Chip((j+1).ToString("00")),choose,swap.Gap(10)).Gap(0,0,0,10));
            }
            content.Add(warning,Info("实验功能。只替换已有队员，保留人数与角色库。新队员随身携带该栏位的技能和装备。",true).Gap(0,9));
            ModalWindow("调整出战队伍","选择角色和栏位，也可以用「上移」交换顺序。",content,600,Cancel(),apply);
        }

        private void BatchPeople()
        {
            if(!Commit())return;
            Draw(true);
            var d=D;
            var scope=Choose(new[]{"全部已育成角色","当前迷宫队伍"},0,"作用范围");
            var preset=Choose(new[]{"保持原有技能","原有技能升到 10 级"}.Concat(Catalog.Builds.Select(x=>x+"  ·  替换五个技能")).ToArray(),0,"技能调整");
            var lv=new CheckBox{Content="等级升至 99",IsChecked=true};
            var stats=new CheckBox{Content="八项属性设为 999"};
            var rank=new CheckBox{Content="稀有度设为 U 并解锁 U 卡"};
            var heal=new CheckBox{Content="恢复发言力和集中力",IsChecked=true};
            var status=Note("",Green,13);
            int[] Targets()=>scope.SelectedIndex==1
                ?(d.InDungeon?d.Party().ToArray():d.Party().Select(d.Master).Distinct().ToArray()):d.Graduates().ToArray();
            void Update()
            {
                rank.Content=d.InDungeon && scope.SelectedIndex==1?"出战稀有度设为 U":"稀有度设为 U 并解锁 U 卡";
                var candidates=Targets();
                string members=string.Join("、",candidates.Take(5).Select(d.Label));
                status.Text=candidates.Length==0?"当前范围内没有角色。":"将调整 "+candidates.Length+" 人   ·   "+members+(candidates.Length>5?" 等":"");
            }
            Update();scope.SelectionChanged+=(s,e)=>Update();
            var content=Col(Caption("作用范围",scope),status.Gap(0,6,0,16),
                Tiles(2,lv.Gap(1,0,0,12),stats.Gap(1,0,0,12),rank.Gap(1,0,0,12),heal.Gap(1,0,0,12)),
                Caption("技能",preset).Gap(0,6),Info("已有额外成长会保留，超过上限时按 999 处理。未选中的项目将保持原样。").Gap(0,14));
            ModalWindow("批量强化","仅修改所选范围内的既有记录，可整批撤销。",content,604,
                Cancel(),Accept("添加到草稿",()=>
                {
                    var targets=Targets();Check(targets.Length>0,"范围内没有可编辑角色。");
                    Modify("批量强化 "+targets.Length+" 人",g=>
                    {
                        foreach(int p in targets)
                        {
                            if(lv.IsChecked==true)g.SetLevel(p,99);
                            if(stats.IsChecked==true)for(int j=0;j<8;j++)g.SetTotal(p,j,999);
                            if(rank.IsChecked==true)g.SetRank(p,2);
                            if(preset.SelectedIndex==1)g.MaxSkills(p);
                            if(preset.SelectedIndex>=2)g.SetSkills(p,Catalog.BuildIds[preset.SelectedIndex-2]);
                            if(heal.IsChecked==true)g.Heal(p);
                        }
                    });
                }));
        }
        private FrameworkElement BoardExtras()
        {
            var d=D;var indices=d.OccupiedHand().ToArray();
            var price=d.NextSkillCost(Student);
            var cards=Tiles(3);
            foreach(int i in indices)
            {
                int id=d.N(Hand+4*i);
                var choice=Choose(Catalog.BoardCards,id,"第 "+(i+1)+" 张手牌");
                Watch(()=>choice.SelectedIndex!=id,g=>g.ChangeHand(i,choice.SelectedIndex),choice);
                cards.Add(Caption("手牌 "+(i+1),choice).Gap(0,0,8,9));
            }
            var panel=Col();
            if(indices.Length>0)panel.Add(Pair(Subtitle("已有手牌"),Txt("只替换已占用的格子",12,Muted)).Gap(0,0,0,12),cards,Rule(8));
            string materials="红 "+price[0]+"    /    蓝 "+price[1]+"    /    绿 "+price[2];
            var pay=Quick("补齐所需碎片","补齐已有技能所需碎片",g=>
            {
                int[] need=g.NextSkillCost(Student);
                for(int j=0;j<3;j++)
                    if(g.N(Shards+4*j)<need[j])g.SetShards(j,Math.Min(999,need[j]));
            },"small");
            pay.IsEnabled=price.Any(n=>n>0);
            panel.Add(Pair(Col(Subtitle("现有技能升满所需碎片"),Txt(materials,13,Green,true).Gap(0,6)),pay),
                Note(price.Any(n=>n>0)?"按技能表逐级相加，参考值不含活动折扣。每色最多补到 999。":"当前快照没有待升级的已学技能。").Gap(0,6));
            return Box(panel);
        }
        private void GearPreset(int p)
        {
            if(!Commit())return;
            Draw(true);
            var d=D;
            var options=Choose(Sets,Catalog.People[d.N(p)].Growth/3==1?1:0,"V3 套装武器");
            var equipment=Col();
            var auto=new CheckBox{Content="从空库存栏位补齐缺少的装备",IsChecked=true};
            void ShowParts()
            {
                equipment.Children.Clear();int i=0;
                foreach(int id in GearSet(options.SelectedIndex))
                {
                    int current=d.N(p+20+8*i);
                    string action=current==id?"已穿戴":d.StockForRecipe(id)>0?"从仓库装备":"需要新增";
                    equipment.Add(GridCols(new double[]{-1,30,-1,95},Txt(Catalog.ItemName(current),13,Muted),
                        Icon("\uE72A",13,Muted),Txt(Catalog.ItemName(id),13,Ink,true),Txt(action,12,action=="需要新增"?Accent:Green,true)).Gap(0,4,0,6));
                    i++;
                }
            }
            options.SelectionChanged+=(s,e)=>{if(options.SelectedIndex>=0)ShowParts();};ShowParts();
            ModalWindow("为 "+d.Label(p)+" 配装","选择一套 V3 装备。替换下来的装备会回到仓库，其他队员的装备保留。",
                Col(options,equipment.Gap(0,17,0,10),auto,Info("实验功能。只使用空闲装备，缺少时按勾选项处理。任一部位失败会取消整套变更。",true).Gap(0,16)),
                610,Cancel(),Accept("添加到草稿",()=>Modify("配装 · "+d.Label(p),g=>g.EquipSet(p,options.SelectedIndex,auto.IsChecked==true))));
        }
        private FrameworkElement Recipe(Item item)
        {
            var d=D;
            if(!item.Craftable)return Info("没有找到这件装备的制作配方。");
            var desc=Col();
            foreach(var row in item.Ingredients())
            {
                int n=d.StockForRecipe(row.Key);
                string part=Catalog.ItemName(row.Key);
                var text=Txt(part,13,Ink).With(part);
                desc.Add(Pair(text,Txt(n+" / "+row.Value,12.5,n>=row.Value?Green:Accent,true).Gap(8)).Gap(0,0,0,7));
            }
            var note=Note("显示可用库存与单件用量。已装备的物品不计入可用库存。");
            var panel=Col(Pair(Subtitle("制作配方"),Chip(item.UnlockFloor==0?"初期":item.UnlockFloor+" F")),Pair(Txt("制作费",13,Muted),Txt(item.CraftPrice.ToString("N0")+" G",13,Ink,true)).Gap(0,12,0,9),desc,note);
            if(!Live)
            {
                var includeG=new CheckBox{Content="同时补足制作费",IsChecked=true,VerticalAlignment=VerticalAlignment.Center};
                var copies=Choose(new[]{"1 份","2 份","3 份","4 份"},0,"配方份数").Wide(90);
                panel.Add(Pair(includeG,copies).Gap(0,13,0,9),ButtonFor("按配方补齐缺少的物品",()=>Modify(item.Name+" 备料",g=>g.SupplyRecipe(item.Id,copies.SelectedIndex+1,includeG.IsChecked==true)),"dark"),
                    Note("只备料，不消耗物品，不改变配方解锁进度。").Gap(0,7));
            }
            return Box(panel);
        }
    }
}