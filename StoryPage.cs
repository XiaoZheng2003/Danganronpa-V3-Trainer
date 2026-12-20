using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using static V3Studio.GameData;
using static V3Studio.UiKit;

namespace V3Studio
{
    public partial class Shell
    {
        private int storySection,giftFilter;
        private string giftQuery="";
        private UIElement StoryMissing()
        {
            Subheading.Text=Locale.T("本篇与红鲑鱼");
            return Scroll(Box(Col(Subtitle(Locale.T("未读取本篇记录")),Note(Live?
                Locale.T("请退出迷宫或培育计划，回到本篇或红鲑鱼的手册菜单后按 F5。也可断开连接，编辑离线存档。"):
                Locale.T("请打开已初始化本篇的 Steam 正式版存档。此页不要求有育成记录。")).Gap(0,9),
                ButtonFor(Live?Locale.T("重新读取"):Locale.T("打开存档"),Live?(Action)Reload:OpenDialog,"dark").Gap(0,13).Centered()),22));
        }
        private UIElement StoryPage()
        {
            Subheading.Text=StoryCatalog.Person(D.H(Hero))+"   /   "+Locale.T("本篇")+"   ·   Lv."+D.H(StoryLevel);
            string[] sections={Locale.T("资源与等级"),Locale.T("羁绊阶段"),Locale.T("辩论技能")};
            for(int i=0;i<sections.Length;i++)
            {
                int section=i;
                HeadActions.Add(ButtonFor(sections[i],()=>{if(!Commit())return;storySection=section;Draw();},
                    i==storySection?"dark":"small").Gap(7));
            }
            if(storySection==1)return BondsPage();
            if(storySection==2)return TrialPage();
            var g=D;
            FrameworkElement Currency(string label,int value,int cap,Action<GameData,int> set)
            {
                var box=Numeric(label,value,0,cap,set);
                return Box(Col(Txt(label,13,Muted,true),box.Gap(0,9),
                    Pair(Txt("0 – "+cap.ToString("N0"),11.5,Muted),
                        Quick(Locale.T("补满"),label,g2=>set(g2,cap),"small")).Gap(0,9)),14);
            }
            var money=Tiles(3,Currency(Locale.T("黑白熊徽章"),g.H(Mono),999,(d,n)=>d.SetCoins(n)).Gap(0,0,10),
                Currency(Locale.T("赌场代币"),g.N(Casino),MaxCasino,(d,n)=>d.SetCasino(n)).Gap(0,0,10),
                Currency(Locale.T("羁绊碎片"),g.H(FriendPoints),999,(d,n)=>d.SetFragments(n)));
            var level=Edit(g.H(StoryLevel).ToString(),Locale.T("等级"),true);
            var xp=Edit(g.N(Experience).ToString(),Locale.T("累计经验"),true);
            bool edit=false;
            level.TextChanged+=(s,e)=>
            {
                if(edit || !int.TryParse(level.Text,out int n) || n<1 || n>99)return;
                edit=true;xp.Text=(n==g.H(StoryLevel)?g.N(Experience):Threshold(n)).ToString();edit=false;
            };
            xp.TextChanged+=(s,e)=>
            {
                if(edit || !int.TryParse(xp.Text,out int n) || n<0 || n>MaxXp)return;
                edit=true;level.Text=LevelFor(n).ToString();edit=false;
            };
            Watch(()=>level.Text!=g.H(StoryLevel).ToString() || xp.Text!=g.N(Experience).ToString(),d=>
            {
                int lv=Number(level,Locale.T("等级"),1,99),amount=Number(xp,Locale.T("累计经验"),0,MaxXp);
                Check(lv==LevelFor(amount),Locale.T("等级与经验不一致。"));d.SetExperience(amount);
            },level,xp);
            int current=g.H(StoryLevel);
            var progress=Box(Col(Pair(Subtitle(Locale.T("主角成长")),Quick(Locale.T("升至 99 级"),Locale.T("主角升至 99 级"),x=>x.SetExperience(MaxXp),"small")),
                GridCols(new double[]{-1,-1.5,-1,-1.35},Caption(Locale.T("等级"),level,"1 – 99").Gap(0,0,13),
                    Caption(Locale.T("累计经验"),xp,"0 – 168,500").Gap(0,0,15),
                    Caption(Locale.T("技能栏容量"),Txt(g.H(SkillCapacity).ToString(),20,Green,true)),
                    Caption(Locale.T("下一级还需经验"),Txt(current==99?"—":Math.Max(0,Threshold(current+1)-g.N(Experience)).ToString("N0"),20,Ink,true))).Gap(0,14),
                Note(Locale.T("等级与累计经验会联动。提交后，技能栏容量随等级同步。")).Gap(0,10)));
            FrameworkElement Difficulty(string name,int index)
            {
                int n=g.H(index);var choice=Choose(StoryCatalog.Difficulty,n,name);
                Watch(()=>choice.SelectedIndex!=n,d=>d.SetDifficulty(index,choice.SelectedIndex),choice);
                return Caption(name,choice);
            }
            var difficulty=Box(Col(Subtitle(Locale.T("学级审判")),Tiles(2,Difficulty(Locale.T("推理难度"),Logic).Gap(0,0,14),
                    Difficulty(Locale.T("动作难度"),ActionDifficulty)).Gap(0,12),
                Note(Locale.T("已开始的审判可能要重新进入后才会使用新难度。")).Gap(0,10)));
            return Scroll(Col(money,progress.Gap(0,13),difficulty.Gap(0,13),
                Wrap(ButtonFor(Locale.T("礼物背包"),()=>Jump(Tab.Gifts)),ButtonFor(Locale.T("红鲑鱼模式"),()=>Jump(Tab.Salmon)).Gap(9)).Gap(0,14)));
        }

        private UIElement BondsPage()
        {
            var list=Col(Info(Locale.T("这里是两位主角各自的交流阶段。赤松篇最高 3，最原篇最高 6。直接跳过阶段可能错过事件，技能和奖励不会自动发放。"),true));
            var body=Col(GridCols(new double[]{-1.5,-1,-1,-1},Txt(Locale.T("角色"),12,Muted,true),
                Txt(Locale.T("赤松篇"),12,Muted,true),Txt(Locale.T("最原篇"),12,Muted,true),Txt(Locale.T("红鲑鱼好感度"),12,Muted,true)));
            for(int i=0;i<16;i++)
            {
                int who=i;string name=StoryCatalog.Person(i);
                UIElement Field(bool ke)
                {
                    if(who==(ke?15:0))return Txt("—",14,Muted);
                    int v=D.Bond(who,ke),max=ke?3:6;
                    if(v>max)return Txt("—",14,Muted);
                    return Numeric(name+(ke?Locale.T(" · 赤松篇"):Locale.T(" · 最原篇")),v,0,max,(g,n)=>g.SetBond(who,ke,n)).Gap(0,0,18);
                }
                body.Add(Rule(7),GridCols(new double[]{-1.5,-1,-1,-1},Txt(name,13,Ink,true),
                    Field(true),Field(false),Txt(i==0?"—":D.Affection(i)+" / 100",13,Muted)));
            }
            return Scroll(list.Add(Box(body).Gap(0,12)));
        }

        private UIElement TrialPage()
        {
            int count=StoryCatalog.Trial.Keys.Count(D.Learned);
            var list=Tiles(2);
            foreach(var t in StoryCatalog.Trial.Values)
            {
                int id=t.Id;
                var button=Quick(Locale.T("习得"),t.Name,g=>g.Learn(id),"small");
                var state=D.Learned(id)?(FrameworkElement)Chip(D.Equipped(id)?Locale.T("已装备"):Locale.T("已习得"),"#DFF6EE",Green):button;
                list.Add(Box(Pair(Col(Txt(t.Name,13,Ink,true).With(t.Name),
                    Txt(Locale.T("技能栏 ")+t.Price+(t.Cost==0?"":"    FP "+t.Cost),12,Muted).Gap(0,4)),state.Gap(4)),12).Gap(0,0,9,9));
            }
            return Scroll(Col(Pair(Subtitle(Locale.T("已习得 ")+count+" / 48"),Quick(Locale.T("习得全部"),Locale.T("习得全部辩论技能"),
                g=>{foreach(var key in StoryCatalog.Trial.Keys)g.Learn(key);},"dark")),
                Note(Locale.T("只添加已习得标记，不自动装备或消耗羁绊碎片。装备组合请在游戏内选择。")).Gap(0,8),
                list.Gap(0,12)));
        }
        private Border SupplyItem(StoryItem item)
        {
            int id=item.Id,original=D.Quantity(id);
            var qty=Numeric(item.Name,original,1,999,(g,n)=>g.SetPresent(id,n));
            string caption="#"+(id+1).ToString("000")+(item.Price>0?"    "+item.Price.ToString("N0")+" C":"");
            return Box(Col(Txt(item.Name,13.5,Ink,true).With(item.Name),Txt(caption,11.5,Muted).Gap(0,4),
                Pair(qty,Quick("+10",item.Name,g=>g.SetPresent(id,Math.Min(999,g.Quantity(id)+10)),"small").Gap(7)).Gap(0,9)),13);
        }
        private UIElement GiftsPage()
        {
            Subheading.Text=Locale.T("常规礼物与消耗品   /   1 – 999");
            HeadActions.Add(Quick(Locale.T("常规礼物各 10"),Locale.T("常规礼物至少 10 件"),g=>g.Supply(false,10),"small").Gap(0,0,8),
                Quick(Locale.T("常规礼物各 999"),Locale.T("补满常规礼物"),g=>g.Supply(false,999),"dark"));
            var filter=Choose(new[]{Locale.T("全部物品"),Locale.T("常规礼物"),Locale.T("消耗品"),Locale.T("尚未持有"),Locale.T("已持有")},giftFilter,Locale.T("筛选礼物")).Wide(165);
            var search=Edit(giftQuery,Locale.T("搜索名称或编号"));var holder=new ContentControl();
            var entries=StoryCatalog.Presents.Values.Select(x=>new{Item=x,Element=SupplyItem(x)}).ToList();
            var grid=Tiles(3);
            void Filter()
            {
                // Retain pending bindings even when a search hides their controls.
                grid.Children.Clear();
                foreach(var row in entries)
                {
                    var item=row.Item;
                    bool show=giftFilter==0 || giftFilter==1 && item.Gift || giftFilter==2 && item.Id>=129 ||
                        giftFilter==3 && D.Quantity(item.Id)==0 || giftFilter==4 && D.Quantity(item.Id)!=0;
                    show&=item.Name.IndexOf(giftQuery.Trim(),StringComparison.OrdinalIgnoreCase)>=0 ||
                        (item.Id+1).ToString("000").Contains(giftQuery.Trim());
                    if(show)grid.Add(row.Element.Gap(0,0,10,10));
                }
                holder.Content=grid.Children.Count==0?(UIElement)Info(Locale.T("没有符合条件的物品")):grid;
            }
            filter.SelectionChanged+=(s,e)=>{giftFilter=filter.SelectedIndex;Filter();};
            search.TextChanged+=(s,e)=>{giftQuery=search.Text;Filter();};
            Filter();
            return Scroll(Col(Pair(SearchField(search,Locale.T("搜索名称或编号")),filter.Gap(10)),
                Note(Locale.T("批量补给只增加常规礼物，不改动纪念品或剧情奖励。0 表示未持有，输入正数即可添加。")).Gap(0,10),holder.Gap(0,12)));
        }
        private UIElement SalmonPage()
        {
            Subheading.Text=Locale.T("约会好感度与外出道具");
            HeadActions.Add(Quick(Locale.T("消耗品各 99"),Locale.T("补给外出道具与钥匙"),g=>g.Supply(true,99),"small").Gap(0,0,8),
                Quick(Locale.T("全员好感 100"),Locale.T("全员好感度 100"),g=>{for(int i=1;i<=15;i++)g.SetAffection(i,100);},"dark"));
            var special=Tiles(3);
            foreach(int id in new[]{141,142,129})special.Add(SupplyItem(StoryCatalog.Presents[id]).Gap(0,0,10));
            var rows=Tiles(3);
            for(int i=1;i<=15;i++)
            {
                int who=i,n=D.Affection(who);
                var name=StoryCatalog.Person(who);
                if(n<0 || n>100){rows.Add(Box(Txt(name+"  —",13,Muted)).Gap(0,0,10,10));continue;}
                var field=Numeric(name+Locale.T(" · 好感度"),n,0,100,(g,v)=>g.SetAffection(who,v)).Wide(66);
                var line=new Grid{Height=4};
                line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(n,GridUnitType.Star)});
                line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(100-n,GridUnitType.Star)});
                var bg=new Border{Background=Paint("#E9ECF3"),CornerRadius=new CornerRadius(2)};
                Grid.SetColumnSpan(bg,2);
                line.Add(bg,new Border{Background=Paint(n==100?Green:Accent),CornerRadius=new CornerRadius(2)});
                rows.Add(Box(Col(Pair(Txt(name,13,Ink,true).With(name),field),line.Gap(0,10)),12).Gap(0,0,10,10));
            }
            return Scroll(Col(special,Info(Locale.T("好感度为 0 至 100。它与本篇羁绊分开保存。提高数值不会自动触发约会或结局。")).Gap(0,13,10,12),
                Pair(Subtitle(Locale.T("约会对象")),Txt(Locale.T("满好感")+"  "+Enumerable.Range(1,15).Count(i=>D.Affection(i)==100)+" / 15",13,Green,true)).Gap(0,0,12,10),rows));
        }
    }
}
