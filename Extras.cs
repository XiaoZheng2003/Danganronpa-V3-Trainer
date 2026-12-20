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
            if(!d.CanAssign){Alert(Locale.T("当前编队无法替换"),Locale.T("此功能要求离线模式，每个现有队员需与育成栏位完全一致。请先在游戏内的据点完成初始编队。"));return;}
            var team=d.Party().ToArray();
            var candidates=d.Graduates().ToArray();
            var labels=candidates.Select(p=>d.Label(p)+"     "+Catalog.Ranks[d.N(p+8)]+"   ·   Lv."+d.N(p+4)).ToArray();
            var controls=new List<ComboBox>();
            var content=Col();
            var warning=Note("",Accent);
            var apply=ButtonFor(Locale.T("更新编队"),()=>
            {
                var positions=controls.Select(c=>candidates[c.SelectedIndex]).ToArray();
                if(positions.Select(p=>Catalog.People[d.N(p)].Index).Distinct().Count()!=positions.Length)
                {
                    warning.Text=Locale.T("同一人物只能有一个栏位出战，请更换重复的队员。");return;
                }
                CloseModal();Modify(Locale.T("调整迷宫队伍"),g=>g.SetParty(positions));
            },"primary");
            int i=0;
            foreach(var t in team)
            {
                int j=i++;
                var choose=Choose(labels,Array.IndexOf(candidates,d.Master(t)),Locale.T("第 ")+(j+1)+Locale.T(" 位队员"));
                controls.Add(choose);
                var swap=ButtonFor(Locale.T("上移"),()=>
                {
                    if(j==0)return;
                    int temp=controls[j-1].SelectedIndex;controls[j-1].SelectedIndex=choose.SelectedIndex;choose.SelectedIndex=temp;
                    warning.Text="";
                },"small");
                swap.IsEnabled=j!=0;
                content.Add(GridCols(new double[]{54,-1,69},Chip((j+1).ToString("00")),choose,swap.Gap(10)).Gap(0,0,0,10));
            }
            content.Add(warning,Info(Locale.T("实验功能。只替换已有队员，保留人数与角色库。新队员随身携带该栏位的技能和装备。"),true).Gap(0,9));
            ModalWindow(Locale.T("调整出战队伍"),Locale.T("选择角色和栏位，也可以用「上移」交换顺序。"),content,600,Cancel(),apply);
        }

        private void BatchPeople()
        {
            if(!Commit())return;
            Draw(true);
            var d=D;
            var scope=Choose(new[]{Locale.T("全部已育成角色"),Locale.T("当前迷宫队伍")},0,Locale.T("作用范围"));
            var preset=Choose(new[]{Locale.T("保持原有技能"),Locale.T("原有技能升到 10 级")}.Concat(Catalog.Builds.Select(x=>x+Locale.T("  ·  替换五个技能"))).ToArray(),0,Locale.T("技能调整"));
            var lv=new CheckBox{Content=Locale.T("等级升至 99"),IsChecked=true};
            var stats=new CheckBox{Content=Locale.T("八项属性设为 999")};
            var rank=new CheckBox{Content=Locale.T("稀有度设为 U 并解锁 U 卡")};
            var heal=new CheckBox{Content=Locale.T("恢复发言力和集中力"),IsChecked=true};
            var status=Note("",Green,13);
            int[] Targets()=>scope.SelectedIndex==1
                ?(d.InDungeon?d.Party().ToArray():d.Party().Select(d.Master).Distinct().ToArray()):d.Graduates().ToArray();
            void Update()
            {
                rank.Content=d.InDungeon && scope.SelectedIndex==1?Locale.T("出战稀有度设为 U"):Locale.T("稀有度设为 U 并解锁 U 卡");
                var candidates=Targets();
                string members=string.Join("、",candidates.Take(5).Select(d.Label));
                status.Text=candidates.Length==0?Locale.T("当前范围内没有角色。"):Locale.T("将调整 ")+candidates.Length+Locale.T(" 人   ·   ")+members+(candidates.Length>5?Locale.T(" 等"):"");
            }
            Update();scope.SelectionChanged+=(s,e)=>Update();
            var content=Col(Caption(Locale.T("作用范围"),scope),status.Gap(0,6,0,16),
                Tiles(2,lv.Gap(1,0,0,12),stats.Gap(1,0,0,12),rank.Gap(1,0,0,12),heal.Gap(1,0,0,12)),
                Caption(Locale.T("技能"),preset).Gap(0,6),Info(Locale.T("已有额外成长会保留，超过上限时按 999 处理。未选中的项目将保持原样。")).Gap(0,14));
            ModalWindow(Locale.T("批量强化"),Locale.T("仅修改所选范围内的既有记录，可整批撤销。"),content,604,
                Cancel(),Accept(Locale.T("添加到草稿"),()=>
                {
                    var targets=Targets();Check(targets.Length>0,Locale.T("范围内没有可编辑角色。"));
                    Modify(Locale.T("批量强化 ")+targets.Length+Locale.T(" 人"),g=>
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
        private static string[] HandEffects=>new[]{
            Locale.T("停在原地"),Locale.T("前进 1 格"),Locale.T("前进 2 格"),Locale.T("前进 3 格"),Locale.T("前进 4 格"),Locale.T("前进 5 格"),Locale.T("前进 6 格"),Locale.T("骰子点数翻倍"),
            Locale.T("抵消绝望格效果"),Locale.T("移至有角色的格子"),Locale.T("重排其他角色位置"),Locale.T("跳到本路线其他格"),
            Locale.T("跳到另一条路线"),Locale.T("直行至转角"),Locale.T("确保手术成功"),Locale.T("下个格子效果翻倍")
        };
        private static string EffectLabel(int id)=>id==8?Locale.T("自动 · 抵消绝望格"):id==14?Locale.T("自动 · 手术成功"):HandEffects[id];
        private void PickHandCard()
        {
            if(!Commit())return;
            Draw(true);
            var source=D;
            if(source.NextHandSlot<0){Alert(Locale.T("无法添加手牌"),Locale.T("请重新读取手牌，最多可持有 5 张。"));return;}
            var grid=Tiles(4);
            for(int i=0;i<Catalog.BoardCards.Length;i++)
            {
                int id=i;
                string name=Catalog.BoardCards[id];
                bool passive=id==8 || id==14;
                string tone=passive?Green:id<=7?"#4056AF":Ink;
                var label=Pair(Txt(name,16,tone,true),passive?Chip(Locale.T("自动"), "#E7F8F2",Green,11):null);
                var tile=ButtonFor(Col(label,Txt(HandEffects[id],12,Muted).Gap(0,5)),()=>
                {
                    CloseModal();
                    if(source!=D || (Live && stale)){Alert(Locale.T("请重新读取"),Locale.T("手牌已变化，原选择未添加。"));return;}
                    Modify(Locale.T("添加手牌 · ")+name,g=>g.AddHand(id));
                },"",Locale.T("添加手牌 · ")+name+" · "+HandEffects[id]).High(68);
                tile.Padding=new Thickness(12,6,12,6);
                tile.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                grid.Add(tile.Gap(4,4,4,4));
            }
            string hint=Locale.T("还可添加 ")+(HandLimit-source.OccupiedHand().Count())+Locale.T(" 张。点击一张加入草稿，可重复选择同一种牌。");
            ModalWindow(Locale.T("添加手牌"),hint,grid.Gap(-4,-4,-4,-4),800,Cancel(Locale.T("返回编辑")));
        }
        private FrameworkElement BoardHand()
        {
            var d=D;
            if(!d.ValidHand)
                return Box(Col(Subtitle(Locale.T("本局手牌")),Note(d.ResolvingDraw?
                    Locale.T("正在处理额外抽到的牌。请先在游戏里选好保留的 5 张，回到掷骰菜单再修改。"):Live?
                    Locale.T("暂时无法核对手牌效果。请回到可掷骰的菜单后按 F5。其他育成数据仍可查看。"):
                    Locale.T("存档中的手牌状态暂时无法识别，已保留原记录。")).Gap(0,8)));
            var indices=d.OccupiedHand().ToArray();
            int available=HandLimit-indices.Length;
            bool canAdd=d.NextHandSlot>=0 && !(Live && stale);
            string tip=Live && stale?Locale.T("请按 F5 重新读取"):available==0?Locale.T("手牌已满，可下拉换牌"):
                !canAdd?Locale.T("暂无可用空位"):Locale.T("还可添加 ")+available+Locale.T(" 张");
            var add=ButtonFor(Locale.T("添加手牌"),PickHandCard,"soft").High(30);
            add.MinHeight=30;add.Padding=new Thickness(12,3,12,3);add.IsEnabled=canAdd;
            var title=Row(Subtitle(Locale.T("本局手牌")),Chip(indices.Length+" / "+HandLimit,"#E6F6F3",Green).Gap(9));
            var header=Pair(title,Row(Txt(tip,12,Muted).Gap(0,0,12),add));
            var cards=Tiles(HandLimit);
            int mismatches=indices.Count(d.EffectMismatch);
            for(int j=0;j<HandLimit;j++)
            {
                if(j>=indices.Length)
                {
                    var blank=ButtonFor(Locale.T("＋  空位"),PickHandCard,"",Locale.T("选择手牌加入草稿"));
                    blank.IsEnabled=canAdd;blank.Foreground=Paint(Muted);blank.Background=Paint(Soft);
                    cards.Add(Col(blank).Gap(5,0,5));
                    continue;
                }
                int slot=indices[j],id=d.HandId(slot);
                var choice=Choose(Catalog.BoardCards,id,Locale.T("第 ")+(j+1)+Locale.T(" 张手牌"));
                var effect=Txt("",11.5,Muted).Gap(1,5);
                void UpdateEffect()
                {
                    int selected=choice.SelectedIndex;
                    if(selected<0)return;
                    bool mismatch=d.EffectMismatch(slot) && selected==id;
                    effect.Text=mismatch?Locale.T("实际效果 · ")+Catalog.BoardCards[d.HandEffect(slot)]:EffectLabel(selected);
                    effect.Foreground=Paint(mismatch?Accent:Muted);
                }
                UpdateEffect();
                choice.SelectionChanged+=(s,e)=>UpdateEffect();
                Watch(()=>choice.SelectedIndex!=id,g=>g.ChangeHand(slot,choice.SelectedIndex),choice);
                cards.Add(Col(choice,effect).Gap(5,0,5));
            }
            var panel=Col(header,cards.Gap(-5,12,-5));
            if(mismatches>0)
            {
                var repair=Quick(Locale.T("按牌面修复"),Locale.T("修复手牌效果"),g=>g.RepairHand(),"soft");
                repair.IsEnabled=!stale;
                panel.Add(Rule(10),Pair(Note(Locale.T("有 ")+mismatches+Locale.T(" 张牌的编号与实际效果不符。修复会先加入草稿，确认应用后生效。"),Accent,12.5),repair.Gap(10)));
            }
            return Box(panel);
        }
        private FrameworkElement BoardExtras()
        {
            var price=D.NextSkillCost(Student);
            var panel=Col();
            string materials=Locale.T("红 ")+price[0]+Locale.T("    /    蓝 ")+price[1]+Locale.T("    /    绿 ")+price[2];
            var pay=Quick(Locale.T("补齐所需碎片"),Locale.T("补齐已有技能所需碎片"),g=>
            {
                int[] need=g.NextSkillCost(Student);
                for(int j=0;j<3;j++)
                    if(g.N(Shards+4*j)<need[j])g.SetShards(j,Math.Min(999,need[j]));
            },"small");
            pay.IsEnabled=price.Any(n=>n>0);
            panel.Add(Pair(Col(Subtitle(Locale.T("现有技能升满所需碎片")),Txt(materials,13,Green,true).Gap(0,6)),pay),
                Note(price.Any(n=>n>0)?Locale.T("按技能表逐级相加，参考值不含活动折扣。每色最多补到 999。"):Locale.T("当前快照没有待升级的已学技能。")).Gap(0,6));
            return Box(panel);
        }
        private void GearPreset(int p)
        {
            if(!Commit())return;
            Draw(true);
            var d=D;
            var options=Choose(Sets,Catalog.People[d.N(p)].Growth/3==1?1:0,Locale.T("V3 套装武器"));
            var equipment=Col();
            var auto=new CheckBox{Content=Locale.T("从空库存栏位补齐缺少的装备"),IsChecked=true};
            void ShowParts()
            {
                equipment.Children.Clear();int i=0;
                foreach(int id in GearSet(options.SelectedIndex))
                {
                    int current=d.N(p+20+8*i);
                    string action=current==id?Locale.T("已穿戴"):d.StockForRecipe(id)>0?Locale.T("从仓库装备"):Locale.T("需要新增");
                    equipment.Add(GridCols(new double[]{-1,30,-1,95},Txt(Catalog.ItemName(current),13,Muted),
                        Icon("\uE72A",13,Muted),Txt(Catalog.ItemName(id),13,Ink,true),Txt(action,12,action==Locale.T("需要新增")?Accent:Green,true)).Gap(0,4,0,6));
                    i++;
                }
            }
            options.SelectionChanged+=(s,e)=>{if(options.SelectedIndex>=0)ShowParts();};ShowParts();
            ModalWindow(Locale.T("为 ")+d.Label(p)+Locale.T(" 配装"),Locale.T("选择一套 V3 装备。替换下来的装备会回到仓库，其他队员的装备保留。"),
                Col(options,equipment.Gap(0,17,0,10),auto,Info(Locale.T("实验功能。只使用空闲装备，缺少时按勾选项处理。任一部位失败会取消整套变更。"),true).Gap(0,16)),
                610,Cancel(),Accept(Locale.T("添加到草稿"),()=>Modify(Locale.T("配装 · ")+d.Label(p),g=>g.EquipSet(p,options.SelectedIndex,auto.IsChecked==true))));
        }
        private FrameworkElement Recipe(Item item)
        {
            var d=D;
            if(!item.Craftable)return Info(Locale.T("没有找到这件装备的制作配方。"));
            var desc=Col();
            foreach(var row in item.Ingredients())
            {
                int n=d.StockForRecipe(row.Key);
                string part=Catalog.ItemName(row.Key);
                var text=Txt(part,13,Ink).With(part);
                desc.Add(Pair(text,Txt(n+" / "+row.Value,12.5,n>=row.Value?Green:Accent,true).Gap(8)).Gap(0,0,0,7));
            }
            var note=Note(Locale.T("显示可用库存与单件用量。已装备的物品不计入可用库存。"));
            var panel=Col(Pair(Subtitle(Locale.T("制作配方")),Chip(item.UnlockFloor==0?Locale.T("初期"):item.UnlockFloor+" F")),Pair(Txt(Locale.T("制作费"),13,Muted),Txt(item.CraftPrice.ToString("N0")+" G",13,Ink,true)).Gap(0,12,0,9),desc,note);
            if(!Live)
            {
                var includeG=new CheckBox{Content=Locale.T("同时补足制作费"),IsChecked=true,VerticalAlignment=VerticalAlignment.Center};
                var copies=Choose(new[]{Locale.T("1 份"),Locale.T("2 份"),Locale.T("3 份"),Locale.T("4 份")},0,Locale.T("配方份数")).Wide(90);
                panel.Add(Pair(includeG,copies).Gap(0,13,0,9),ButtonFor(Locale.T("按配方补齐缺少的物品"),()=>Modify(item.Name+Locale.T(" 备料"),g=>g.SupplyRecipe(item.Id,copies.SelectedIndex+1,includeG.IsChecked==true)),"dark"),
                    Note(Locale.T("只备料，不消耗物品，不改变配方解锁进度。")).Gap(0,7));
            }
            return Box(panel);
        }
    }
}