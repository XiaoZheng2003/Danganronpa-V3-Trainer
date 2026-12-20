using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using System.Linq;
using System.Reflection;
using System.Globalization;
using System.Threading;

namespace V3Studio
{
    internal static class Entry
    {
        [STAThread]
        internal static int Main(string[] args)
        {
            try
            {
                Thread.CurrentThread.CurrentCulture=CultureInfo.GetCultureInfo("zh-CN");
                Thread.CurrentThread.CurrentUICulture=CultureInfo.GetCultureInfo("zh-CN");
                var app=new Application {ShutdownMode=ShutdownMode.OnMainWindowClose};
#if UITEST
                return Shell.CheckUi(args);
#else
                app.DispatcherUnhandledException+=(o,e)=>
                {
                    MessageBox.Show("操作未能完成。请检查输入和数据源。\n\n"+e.Exception.GetBaseException().Message,"V3 育成工坊",MessageBoxButton.OK,MessageBoxImage.Warning);
                    e.Handled=true;
                };
                var shell=new Shell(args.FirstOrDefault(p=>p.EndsWith(".dat",StringComparison.OrdinalIgnoreCase) && File.Exists(p)));
                return app.Run(shell);
#endif
            }
            catch(Exception ex)
            {
#if UITEST
                File.WriteAllText(Path.Combine("work","uitest-error.txt"),ex.ToString());
#else
                MessageBox.Show(ex.GetBaseException().Message,"V3 育成工坊 · 启动失败",MessageBoxButton.OK,MessageBoxImage.Error);
#endif
                return 1;
            }
        }
    }
}