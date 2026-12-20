using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using static V3Studio.UiKit;
using static V3Studio.GameData;

namespace V3Studio
{
    public partial class Shell
    {
        private static bool Matches(string q,params string[] words)
        {
            string cleaned=q.Replace(" ","").Replace("　","").Trim();
            return cleaned.Length==0 || words.Where(x=>x!=null).Any(x=>x.Replace(" ","").IndexOf(cleaned,StringComparison.OrdinalIgnoreCase)>=0);
        }
        private static TextBlock Subtitle(string text)=>Txt(text,16,Ink,true);
        private static Border Badge(string text)=>Chip(text,"#E2F6F0",Green,11.5);
        private UIElement PeoplePage()
        {
            var all=D.Graduates().Concat(D.Party().Where(t=>!D.InDungeon && D.Master(t)==t)).ToList();
            Subheading.Text=all.Count+Locale.T(" 名已毕业角色   ·   ")+(D.InDungeon?Locale.T("这里修改毕业记录，当前出战状态请到「绝望迷宫」查看"):
                Live?Locale.T("当前未检测到出战队伍"):Locale.T("按人物与栏位同步存档队伍"));
            if(Live && D.HasBoard)HeadActions.Add(ButtonFor(Locale.T("本局 · ")+Catalog.Name(D.N(Student)),()=>Jump(Tab.Board),"soft").Gap(0,0,8));
            if(all.Count>0)HeadActions.Add(ButtonFor(Locale.T("批量强化"),BatchPeople).Gap(0,0,8));
            if(!Live) HeadActions.Add(ButtonFor(Locale.T("＋  新建角色"),CreateGraduate,"dark",Locale.T("仅使用空栏，不覆盖已有角色")));
            if(all.Count==0)
                return Box(Col(Subtitle(Locale.T("还没有已育成角色")).Centered(),Note(Live?Locale.T("可以先切换到角色卡片页，或在存档模式中创建角色。"):Locale.T("可以直接新建一名 99 级角色，也可以在游戏内完成首次培育。")).Gap(0,8)).Centered());
            if(!all.Contains(personAt))
                personAt=all.FirstOrDefault(p=>D.N(p)==1);
            if(!all.Contains(personAt))personAt=all[0];
            var query=Edit(rosterQuery,Locale.T("搜索角色名、系列或类型"));
            var list=new ListBox().With(Locale.T("已育成角色"));
            var count=Txt("",12,Muted);
            var empty=Note(Locale.T("没有匹配的角色。")).Centered();
            bool filtering=false;
            void Populate()
            {
                filtering=true;
                rosterQuery=query.Text;
                list.Items.Clear();
                foreach(int p in all)
                {
                    var person=Catalog.People[D.N(p)];
                    if(!Matches(rosterQuery,person.Name,person.Series,person.Type))continue;
                    int slot=D.N(p+12)+1;
                    bool party=p>=Team || D.Partner(p)!=0;
                    var line=Pair(Txt(person.Name,13.5,Ink,true),party?Txt(Locale.T("在队"),11.5,Green,true).Gap(4):null);
                    var details=Txt("Lv."+D.N(p+4)+Locale.T("   ·   栏 ")+slot,11.5,Muted).Gap(0,4);
                    var item=new ListBoxItem{Tag=p,Content=Pair(Rank(D.N(p+8)).Gap(0,0,10),Col(line,details),0,-1)}.With(D.Label(p));
                    list.Items.Add(item);if(p==personAt)item.IsSelected=true;
                }
                count.Text=list.Items.Count+Locale.T(" 人");empty.Visibility=list.Items.Count==0?Visibility.Visible:Visibility.Collapsed;
                if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);
                filtering=false;
            }
            Populate();
            query.TextChanged+=(s,e)=>Populate();
            list.SelectionChanged+=(o,e)=>
            {
                if(filtering || !(list.SelectedItem is ListBoxItem chosen))return;
                int next=(int)chosen.Tag;
                if(next==personAt)return;
                if(!Commit()){Populate();return;}
                personAt=next;message="";Draw();
            };
            var lhs=Box(Rows(Col(Pair(Subtitle(Locale.T("角色列表")),count).Gap(3,2,3,12),SearchField(query,Locale.T("搜索姓名或系列")).Gap(1,0,1,10)),
                new Grid().Add(list,empty)),12).Gap(0,0,14);
            var rhs=Scroll(CharacterEditor(personAt,false));
            return Pair(lhs,rhs,224,-1);
        }
        private FrameworkElement CharacterEditor(int p,bool board)
        {
            var g=D;
            var person=Catalog.People[g.N(p)];
            int t=p>=Team?p:g.Partner(p);
            var name=Note(person.Name,Ink,19);name.FontWeight=FontWeights.Bold;
            var tags=Wrap(Chip(person.Series).Gap(0,0,6,3),Chip(person.Type).Gap(0,0,6,3),
                board?Chip(Live?Locale.T("正在育成"):Locale.T("中断存档"),Pale,Accent):Chip(Locale.T("栏 ")+(g.N(p+12)+1)).Gap(0,0,6,3),
                t!=0?Badge(Locale.T("队员 ")+((t-Team)/Stride+1)):null);
            var personLine=Col(name,tags.Gap(0,6));
            var level=Numeric(Locale.T("等级"),g.N(p+4),1,99,(d,n)=>d.SetLevel(p,n));
            bool deployed=g.InDungeon && p>=Team;
            var grade=Choose(new[]{Locale.T("N  ·  普通"),Locale.T("S  ·  稀有"),Locale.T("U  ·  极稀有")},g.N(p+8),deployed?Locale.T("仅调整当前出战稀有度"):Locale.T("调整稀有度时自动解锁对应角色卡"));
            Watch(()=>grade.SelectedIndex!=g.N(p+8),d=>d.SetRank(p,grade.SelectedIndex),grade);
            var banner=GridCols(new double[]{-1,85,132},personLine.Gap(0,0,8),Caption(Locale.T("等级"),level.Gap(0,0,10)),Caption(Locale.T("稀有度"),grade));
            var stats=Tiles(4).Gap(-5,2,-5,0);
            for(int j=0;j<8;j++)
            {
                int index=j;string title=Catalog.Stats[j];
                int raw=g.Total(p,j),equip=g.EquipBonus(p,j),effective=g.Effective(p,j);
                var box=Numeric(title,raw,1,999,(d,n)=>d.SetTotal(p,index,n));
                string detail=deployed?(equip==0?"":Locale.T("装备 +")+equip+"%"):j<2?g.N(p+56+12*j)+" / "+effective:equip==0?"":"→ "+effective;
                var side=Txt(detail,12,Green,true).Gap(5);
                var line=Pair(Txt(title,12.5,Muted,true),side);
                string tip=Locale.T("成长 ")+g.Base(p,j).ToString("0.##")+Locale.T("，额外 ")+g.Extra(p,j).ToString("0.##")+Locale.T("，装备 ")+equip+Locale.T("%，最终 ")+effective;
                if(j<2)tip+=Locale.T("，当前 ")+g.N(p+56+12*j);
                stats.Add(Col(line.Gap(0,0,0,5),box).With(tip).Gap(5,8,5,3));
            }
            var quick=Wrap(
                Quick(Locale.T("升至 99 级"),person.Name+Locale.T(" 升至 99 级"),d=>d.SetLevel(p,99),"small",Locale.T("按角色成长类型重算基础属性，保留已有额外成长")).Gap(0,0,7,4),
                Quick(Locale.T("八维 999"),person.Name+Locale.T(" 八项属性最大化"),d=>{for(int j=0;j<8;j++)d.SetTotal(p,j,999);},"small").Gap(0,0,7,4),
                Quick(Locale.T("恢复状态"),person.Name+Locale.T(" 恢复发言力和集中力"),d=>d.Heal(p),"small",Locale.T("回满发言力与集中力")).Gap(0,0,7,4),
                Quick(Locale.T("技能满级"),person.Name+Locale.T(" 技能满级"),d=>d.MaxSkills(p),"small").Gap(0,0,7,4));
            UIElement combat=null;
            if(deployed)
            {
                var values=GridCols(new double[]{-1.55,-1.55,-1,-1,-1,-1,-1,-1});
                for(int j=0;j<8;j++)
                {
                    string final=(j<2?g.N(p+56+12*j)+" / ":"")+g.Effective(p,j);
                    var cell=Col(Txt(Catalog.Stats[j],11.5,Muted),Txt(final,15,Green,true).Gap(0,3));
                    Grid.SetColumn(cell,j);values.Add(cell.Gap(5,0,0,0));
                }
                combat=Box(Col(Txt(Locale.T("出战数值  ·  含装备"),12.5,Green,true).Gap(5,0,0,7),values),10,"#F0F9F6",7,"Transparent").Gap(0,12,0,0);
            }
            var numbers=Box(Col(banner,combat,Rule(12),Pair(Subtitle(deployed?Locale.T("调整装备前属性"):Locale.T("属性")),
                Txt(deployed?Locale.T("输入数值后按回车，预览上方出战数值"):Locale.T("绿字为当前值 / 上限   ·   → 含装备"),12,Muted)),
                stats,quick.Gap(0,12,0,0)));
            var content=Col(numbers,SkillEditor(p).Gap(0,13));
            if(!board)content.Add(GearEditor(p).Gap(0,13));
            content.Add(Note(deployed?Locale.T("调整等级会重算基础成长并恢复状态。这里仅修改当前出战记录，不会同步修改毕业角色或解锁卡片。"):
                Locale.T("调整等级会重算基础成长，并补满发言力与集中力。按回车可先查看结果。稀有度变更会一并解锁对应卡片。")).Gap(2,12,0,5));
            return content;
        }

        private Border SkillEditor(int at)
        {
            var g=D;
            var init=g.Skills(at);
            var groups=Catalog.Skills.ToArray();
            var types=new ComboBox[5];var levels=new ComboBox[5];
            var lines=Col();
            var preset=Choose(Catalog.Builds,skillBuild,Locale.T("选择五技能组合")).Wide(132);
            preset.SelectionChanged+=(s,e)=>{if(preset.SelectedIndex>=0)skillBuild=preset.SelectedIndex;};
            var pick=ButtonFor(Locale.T("套用"),()=>Modify(Catalog.Builds[skillBuild],d=>d.SetSkills(at,Catalog.BuildIds[skillBuild])),"small",
                Locale.T("用所选组合替换 5 个技能栏，全部为 10 级"));
            var caption=Pair(Subtitle(Locale.T("习得技能")),Row(preset,pick.Gap(7)));
            lines.Add(caption.Gap(0,0,0,10));
            for(int i=0;i<5;i++)
            {
                int index=i;
                var sk=Catalog.SkillById.TryGetValue(init[i],out var v)?v:null;
                var type=types[i]=Choose(groups,sk==null?-1:Array.IndexOf(groups,sk),Locale.T("技能 ")+(i+1));
                var lv=levels[i]=Choose(Enumerable.Range(1,10).Select(x=>"Lv."+x).ToArray(),
                    init[i]==0?9:Catalog.SkillLevel(init[i])-1,Locale.T("技能 ")+(i+1)+Locale.T(" 的等级"));
                var usage=Txt("",12,Muted);
                void Cost()
                {
                    var chosen=type.SelectedItem as Skill;
                    lv.IsEnabled=chosen!=null && chosen.First!=0;
                    if(!lv.IsEnabled){usage.Text=sk==null?Locale.T("未知 #")+init[index]:"—";return;}
                    int c=chosen.Cost[Math.Max(0,lv.SelectedIndex)];
                    usage.Text=c>0?Locale.T("消耗 ")+c:Locale.T("无消耗");
                }
                Cost();
                type.SelectionChanged+=(s,e)=>Cost();lv.SelectionChanged+=(s,e)=>Cost();
                lines.Add(GridCols(new double[]{31,-1,96,76},Txt("0"+(i+1),12,Muted,true),
                    type,lv.Gap(8),usage.Gap(12)).Gap(0,0,0,7));
            }
            int[] Values()=>Enumerable.Range(0,5).Select(j=>types[j].SelectedItem is Skill v?v.Id(levels[j].SelectedIndex+1):init[j]).ToArray();
            Watch(()=>!init.SequenceEqual(Values()),d=>d.SetSkills(at,Values()),types.Concat(levels).Cast<Control>().ToArray());
            lines.Add(Note(Locale.T("同种技能限 1 个。套用组合会替换五个技能槽，写入时按游戏编号排序。")).Gap(0,3));
            return Box(lines);
        }
        private Border GearEditor(int p)
        {
            var d=D;
            bool editable=!Live && p<Team;
            var tools=Row(editable?ButtonFor(Locale.T("一键配装"),()=>GearPreset(p),"small").Gap(0,0,10):null,ButtonFor(Locale.T("装备仓库  →"),()=>Jump(Tab.Gear),"link"));
            var panel=Col(Pair(Subtitle(Locale.T("装备")),tools).Gap(0,0,0,9));
            for(int i=1;i<=5;i++)
            {
                int kind=i,o=p+16+8*(i-1), serial=d.N(o),currentId=d.N(o+4);
                var options=new List<BagEntry>{new BagEntry{Id=0,Serial=-1,Kind=kind}};
                options.AddRange(d.Entries(kind).Where(e=>!e.Used || e.Serial==serial).OrderByDescending(e=>e.Id));
                int index=options.FindIndex(e=>e.Serial==serial);
                var select=Choose(options,index,Locale.T("装备 · ")+Catalog.Slots[i]);
                select.IsEnabled=editable && index>=0;
                var detail=Note(currentId==0?"":Catalog.Items.TryGetValue(currentId,out var item)?item.Bonus:Locale.T("未知装备"),Green,12);
                if(editable && index>=0)
                    Watch(()=>select.SelectedIndex!=index,g=>g.Equip(p,kind,((BagEntry)select.SelectedItem).Serial),select);
                panel.Add(GridCols(new double[]{52,-1.15,-1},Txt(Catalog.Slots[i],13,Muted,true),
                    editable && index>=0?(UIElement)select:Txt(Catalog.ItemName(currentId),13,Ink,true),detail.Gap(10)).Gap(0,0,0,8));
            }
            panel.Add(Note(editable?Locale.T("可选未占用的装备。名称后的数字是库存序号，换装时会同步库存归属。"):Locale.T("实时模式或未关联的队员仅可查看装备。")));
            return Box(panel);
        }

        private void CreateGraduate()
        {
            if(!Commit())return;
            Draw(true);
            var people=Catalog.Cards.Where(c=>Enumerable.Range(0,3).Any(i=>D.N(Address(c.Index,i))==0)).ToArray();
            if(people.Length==0){Alert(Locale.T("没有空位"),Locale.T("所有角色的 3 个栏位都已使用。"));return;}
            var who=Choose(people,0,Locale.T("选择角色"));
            var which=Choose(new string[0],-1,Locale.T("选择空栏位"));
            var rank=Choose(new[]{"N","S","U"},2,Locale.T("选择稀有度"));
            var build=Choose(Catalog.Builds,0,Locale.T("技能组合"));
            var skillHint=Note("");
            int[] free=new int[0];
            void SlotsForPerson()
            {
                if(!(who.SelectedItem is Person c))return;
                free=Enumerable.Range(0,3).Where(i=>D.N(Address(c.Index,i))==0).ToArray();
                which.ItemsSource=free.Select(i=>Locale.T("栏位 ")+(i+1)).ToArray();which.SelectedIndex=0;
            }
            void UpdatePreset()
            {
                if(build.SelectedIndex>=0)skillHint.Text=string.Join("  /  ",Catalog.BuildIds[build.SelectedIndex].Select(Catalog.SkillName));
            }
            who.SelectionChanged+=(o,e)=>SlotsForPerson();SlotsForPerson();
            build.SelectionChanged+=(o,e)=>UpdatePreset();UpdatePreset();
            var content=Col(GridCols(new double[]{-2,-1,-1},Caption(Locale.T("角色"),who.Gap(0,0,10)),Caption(Locale.T("空栏位"),which.Gap(0,0,10)),Caption(Locale.T("稀有度"),rank)),
                Caption(Locale.T("技能组合"),build).Gap(0,15),skillHint.Gap(0,9),Info(Locale.T("新建角色为实验功能。仅使用空栏，并解锁对应卡片。建议先导出副本检查。"),true).Gap(0,15));
            ModalWindow(Locale.T("新建育成角色"),Locale.T("创建一名 99 级角色，使用该角色的基础成长与五个满级技能。"),content,590,
                Cancel(),Accept(Locale.T("添加到草稿"),()=>
                {
                    var person=(Person)who.SelectedItem;
                    int slot=free[which.SelectedIndex];
                    if(!Commit(Locale.T("新建 ")+person.Name,d=>d.AddGraduate(person,slot,rank.SelectedIndex,build.SelectedIndex)))return;
                    personAt=Address(person.Index,slot);rosterQuery="";Draw();
                }));
        }
    }
}