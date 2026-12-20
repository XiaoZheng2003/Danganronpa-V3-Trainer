#if UITEST
using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static V3Studio.GameData;

namespace V3Studio
{
    public partial class Shell
    {
        private static IEnumerable<T> Visuals<T>(DependencyObject root) where T:DependencyObject
        {
            if(root is T t)yield return t;
            for(int j=0;j<VisualTreeHelper.GetChildrenCount(root);j++)
                foreach(var child in Visuals<T>(VisualTreeHelper.GetChild(root,j)))yield return child;
        }
        internal static int CheckUi(string[] args)
        {
            string src=args[0],folder=args[1];
            Directory.CreateDirectory(folder);
            SaveFiles.BackupHome=Path.GetFullPath(Path.Combine(folder,"Backups"));
            var events=new List<string>();
            Action<string> log=msg=>{events.Add(msg);File.WriteAllLines(Path.Combine(folder,"ui.txt"),events,new UTF8Encoding(false));};
            var w=new Shell(src);
            log("Detected "+w.files.Count+" entries.");
            if(args.Contains("--check-default"))
            {
                var found=SaveFiles.Discover().ToArray();
                if(found.Length>0)log("Default selection "+found[0].Slot+" | "+found[0].Ready);
            }
            int width=args.Length>=3?int.Parse(args[2]):1200,height=args.Length>=4?int.Parse(args[3]):770;
            var root=w.CanvasRoot;
            void Layout()
            {
                root.Measure(new Size(width,height));
                root.Arrange(new Rect(0,0,width,height));
                root.UpdateLayout();
                w.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                root.UpdateLayout();
            }
            void Snap(string title)
            {
                Layout();
                var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bmp.Render(root);
                var enc=new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bmp));
                using(var f=File.Create(Path.Combine(folder,title+".png")))enc.Save(f);
                log(title+" "+w.StatusMain.Text+" | "+w.Subheading.Text+" | width="+w.Body.ActualWidth+" height="+w.Body.ActualHeight);
            }
            void Assert(bool ok,string tag)
            {
                if(!ok)throw new InvalidOperationException("UI: "+tag+" -> "+w.StatusMain.Text+" "+w.ModalTitle.Text);
                log("PASS  "+tag);
            }
            void Press(string label)
            {
                Layout();
                var target=Visuals<Button>(w.InOverlay?(DependencyObject)w.Overlay:w.CanvasRoot).FirstOrDefault(x=>x.IsEnabled && x.Content as string==label);
                if(target==null || !target.IsEnabled)throw new InvalidOperationException("button "+label);
                target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,target));
                Layout();
            }
            void Fill(string field,string text)
            {
                Layout();
                var ctl=Visuals<TextBox>(w.Body).First(x=>AutomationProperties.GetName(x).StartsWith(field));
                ctl.Text=text;
            }
            log("UI TEST START");
            Snap("01-People");
            Assert(w.Ready && !w.Live && !w.Dirty,"starts clean");
            foreach(Tab tab in Enum.GetValues(typeof(Tab)))
            {
                w.Jump(tab);Snap("0"+((int)tab+1)+"-"+tab);
            }
            w.Jump(Tab.People);
            w.mainScroll.ScrollToBottom();Snap("09-Skills");
            w.CreateGraduate();Snap("10-Add");w.CloseModal();
            if(args.Length>4 && args[4]=="--pages")return 0;
            int p=w.personAt;
            Fill("等级","120");w.Jump(Tab.Gear);Layout();
            Assert(w.InOverlay && w.tab==Tab.People,"refuses invalid level");w.CloseModal();
            Fill("等级","70");Fill("体力","412");w.Jump(Tab.Dungeon);
            Assert(w.D.N(p+4)==70 && w.D.Total(p,3)==412,"numeric controls");
            Press("全队技能满级");Press("全队 99 级");Press("全队恢复");Fill("持有 G","428496");
            w.Jump(Tab.Cards);Press("全部 159 张");
            w.Jump(Tab.Materials);Press("已有补至 99");Press("全素材 99");
            w.Jump(Tab.Gear);Press("V3 装备各 4 件");
            w.Jump(Tab.People);Press("＋  新建角色");Layout();Press("添加到草稿");
            Assert(w.D.N(Gold)==428496 && w.D.CardCount==159 && w.D.Entries(6).Count()==200 && w.D.Graduates().Count()>w.session.Source.Graduates().Count(),"batch actions and add");
            Press("预览并写入");Snap("11-Review");Assert(w.InOverlay && w.ModalTitle.Text.Contains("存档"),"preview only");
            w.CloseModal();w.Undo();w.Redo();Layout();Assert(w.D.Graduates().Count()>w.session.Source.Graduates().Count(),"undo redo");
            w.Jump(Tab.Safety);w.ManualBackup();Snap("12-Backups");
            Assert(SaveFiles.ListBackups(w.selected.File).Count()==1,"manual backup");
            w.Jump(Tab.People);Press("重置");Press("放弃草稿");
            Assert(!w.Dirty && Changes.Equal(File.ReadAllBytes(src),w.D.Data),"reset without changes");
            w.OpenSlot(null);Snap("13-Empty");
            // Every actual Save and Restore click below targets a newly-created sandbox file.
            if(args.Length>4 && args[4]=="--deep")
            {
                var before=File.ReadAllBytes(src);
                string dir=Path.GetFullPath(Path.Combine(folder,"test-"+Guid.NewGuid().ToString("N")));
                Directory.CreateDirectory(dir);
                string copy=Path.Combine(dir,"SAVE-DATA99.dat");
                File.Copy(src,copy,false);
                w.OpenPath(copy);
                Assert(SamePath(copy,w.selected.File) && !SamePath(src,w.selected.File),"separate working copy");
                Press("批量强化");Snap("14-Batch");Press("添加到草稿");
                Assert(w.D.Graduates().All(x=>w.D.N(x+4)==99),"upgrade multiple");
                int index=w.personAt;
                Press("一键配装");Snap("20-Outfit");Press("添加到草稿");
                Assert(w.D.N(index+20)>0 && w.D.N(index+52)==1180 && w.D.N(index+36)==1140,"automated gear");
                w.Jump(Tab.Dungeon);
                int prior=w.D.N(Team+Stride);
                Press("调整编队");Press("上移");Snap("15-Party");Press("更新编队");
                Assert(w.D.N(Team)==prior,"change party");
                w.gearId=1020;w.Jump(Tab.Gear);Layout();
                w.mainScroll.ScrollToBottom();Snap("16-Recipe");Press("按配方补齐缺少的物品");
                Assert(Catalog.Items[1020].Ingredients().All(kv=>w.D.StockForRecipe(kv.Key)>=kv.Value),"prepare ingredients");
                w.matId=2101;w.Jump(Tab.Materials);Fill("素材数量","75");w.Jump(Tab.Cards);
                Assert(w.D.CountItem(2101)==75,"material through UI");
                Press("全员 U 卡");
                Assert(Catalog.Cards.All(c=>(w.D.Data[CardFlags+c.Index-1]&4)!=0),"U cards");
                w.Jump(Tab.Board);
                if(w.D.HasBoard)
                {
                    Press("三色各 999");w.mainScroll.ScrollToBottom();Snap("17-Training");
                    Assert(w.D.N(Shards+4)==999,"training controls");
                }
                w.Jump(Tab.Dungeon);
                var expected=w.D.Copy();Press("预览并写入");Assert(SamePath(copy,w.selected.File),"confirm sandbox");
                Press("备份并写入");Snap("18-Saved");
                Assert(Changes.Equal(File.ReadAllBytes(copy),expected.Data) && !w.Dirty,"save from UI");
                Press("查看备份");Press("预览恢复");Snap("19-Restore");Press("确认恢复");
                Assert(Changes.Equal(File.ReadAllBytes(copy),before),"restore from UI");
                Assert(Changes.Equal(File.ReadAllBytes(src),before),"real input unchanged");
                Assert(SaveFiles.ListBackups(copy).Count()==2,"two automatic backups");
                Assert(!w.Dirty && w.D.CardCount==w.session.Source.CardCount,"clean after restore");
                w.OpenSlot(null);
            }
            log("UI TEST PASS");
            return 0;
        }
    }
}
#endif