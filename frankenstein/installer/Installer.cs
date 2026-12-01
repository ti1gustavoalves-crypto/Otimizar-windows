using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Instalar Frankenstein TI")]
[assembly: AssemblyProduct("Frankenstein TI Installer")]
[assembly: AssemblyVersion("0.6.0.0")]
[assembly: AssemblyFileVersion("0.6.0.0")]
namespace FrankensteinSetup
{
    internal static class Setup
    {
        internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","FrankensteinTI");
        internal const string RegPath=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\FrankensteinTI";
        [STAThread] static void Main(string[] args)
        {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm(Array.IndexOf(args,"--uninstall")>=0));
        }
        public static void Shortcut(string folder,bool create)
        {
            string path=Path.Combine(folder,"Frankenstein TI.lnk");
            Type type=Type.GetTypeFromProgID("WScript.Shell"); object shell=Activator.CreateInstance(type); object link=null;
            try
            {
                if(!create&&!File.Exists(path))return;
                link=type.InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{path}); Type t=link.GetType();
                if(create)
                {
                    t.InvokeMember("TargetPath",BindingFlags.SetProperty,null,link,new object[]{Path.Combine(Root,"App","FrankensteinTI.exe")});
                    t.InvokeMember("WorkingDirectory",BindingFlags.SetProperty,null,link,new object[]{Path.Combine(Root,"App")});
                    t.InvokeMember("Description",BindingFlags.SetProperty,null,link,new object[]{"Frankenstein TI · central de suporte"});
                    t.InvokeMember("Save",BindingFlags.InvokeMethod,null,link,null);
                }
                else
                {
                    string target=Convert.ToString(t.InvokeMember("TargetPath",BindingFlags.GetProperty,null,link,null));
                    if(string.Equals(target,Path.Combine(Root,"App","FrankensteinTI.exe"),StringComparison.OrdinalIgnoreCase))File.Delete(path);
                }
            }
            finally { if(link!=null)Marshal.FinalReleaseComObject(link);Marshal.FinalReleaseComObject(shell); }
        }
        public static void Register()
        {
            // Immutable per-content copy: an older maintenance EXE may still be running.
            string maintenance=Deployment.PublishMaintenance(Root,Application.ExecutablePath);
            using(var key=Registry.CurrentUser.CreateSubKey(RegPath))
            {
                key.SetValue("DisplayName","Frankenstein TI");key.SetValue("DisplayVersion","0.6.0");key.SetValue("Publisher","Gustavo Alves");key.SetValue("InstallLocation",Root);key.SetValue("DisplayIcon",Path.Combine(Root,"App","FrankensteinTI.exe"));
                key.SetValue("UninstallString","\""+maintenance+"\" --uninstall");key.SetValue("NoModify",1,RegistryValueKind.DWord);key.SetValue("NoRepair",1,RegistryValueKind.DWord);
            }
        }
        internal static string LogFailure(string root,string phase,Exception error)
        {
            string text="Frankenstein TI Installer "+Assembly.GetExecutingAssembly().GetName().Version+"\r\nData: "+DateTime.Now.ToString("o")+"\r\nEtapa: "+phase+"\r\nDestino: "+root+"\r\n\r\n"+error;
            foreach(string folder in new[]{Path.Combine(root,"Dados","Instalacao"),Path.Combine(Path.GetTempPath(),"FrankensteinTI-Logs")})try{Directory.CreateDirectory(folder);string file=Path.Combine(folder,"instalacao-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+".txt");File.WriteAllText(file,text,System.Text.Encoding.UTF8);return file;}catch{}
            return null;
        }
    }
    internal sealed class SetupForm : Form
    {
        bool running, uninstall;
        Button action, launch, log; Label status,title; CheckBox desktop;string logPath;
        public SetupForm(bool remove)
        {
            uninstall=remove;Text=remove?"Desinstalar Frankenstein TI":"Instalar Frankenstein TI 0.6.0";ClientSize=new Size(720,430);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;BackColor=Color.FromArgb(10,16,21);ForeColor=Color.FromArgb(241,247,245);Font=new Font("Segoe UI",10);
            var rail=new Panel{Dock=DockStyle.Left,Width=184,BackColor=Color.FromArgb(8,14,18)};
            var brand=new Label{Text="F / TI",Font=new Font("Segoe UI",26,FontStyle.Bold),ForeColor=Color.FromArgb(105,240,176),Location=new Point(24,34),Size=new Size(140,48)};
            var product=new Label{Text="FRANKENSTEIN\r\nWORKBENCH",Font=new Font("Segoe UI",9,FontStyle.Bold),ForeColor=Color.FromArgb(241,247,245),Location=new Point(26,100),Size=new Size(140,48)};
            var setup=new Label{Text="SETUP  /  0.6.0",Font=new Font("Segoe UI",7.5f,FontStyle.Bold),ForeColor=Color.FromArgb(105,240,176),Location=new Point(26,365),Size=new Size(140,24)};rail.Controls.AddRange(new Control[]{brand,product,setup});
            title=new Label{Text=remove?"Desinstalar a central":"Prepare sua nova bancada",Font=new Font("Segoe UI",20,FontStyle.Bold),Location=new Point(216,42),Size=new Size(470,45)};
            var eyebrow=new Label{Text=remove?"REMOÇÃO SEGURA":"INSTALAÇÃO  /  ATUALIZAÇÃO",Font=new Font("Segoe UI",7.5f,FontStyle.Bold),ForeColor=Color.FromArgb(105,240,176),Location=new Point(218,22),Size=new Size(350,18)};
            status=new Label{Text=remove?"Remove o aplicativo e seus atalhos. Históricos, backups e versões anteriores permanecem na pasta de instalação.":"Instalação por usuário, atualização protegida pelo GitHub e dados preservados entre versões.\r\n\r\nDestino\r\n"+Setup.Root,Location=new Point(218,112),Size=new Size(468,132),ForeColor=Color.FromArgb(156,176,184)};
            desktop=new CheckBox{Text="Criar atalho na Área de Trabalho",Checked=true,Location=new Point(218,270),Size=new Size(400,28),Visible=!remove,FlatStyle=FlatStyle.Flat};
            action=new Button{Text=remove?"Desinstalar":"Instalar / atualizar",Location=new Point(466,352),Size=new Size(220,46),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(105,240,176),ForeColor=Color.FromArgb(10,16,21),Font=new Font("Segoe UI",9.5f,FontStyle.Bold),UseVisualStyleBackColor=false};
            launch=new Button{Text="Abrir Frankenstein TI",Location=new Point(218,352),Size=new Size(232,46),FlatStyle=FlatStyle.Flat,Visible=false};
            status.AutoEllipsis=true;
            log=new Button{Text="Abrir registro da falha",Location=new Point(218,352),Size=new Size(232,46),FlatStyle=FlatStyle.Flat,Visible=true,Enabled=false,BackColor=Color.FromArgb(20,30,38),ForeColor=Color.White,UseVisualStyleBackColor=false};
            log.Click+=delegate{if(!string.IsNullOrEmpty(logPath))try{Process.Start(new ProcessStartInfo("notepad.exe","\""+logPath+"\""){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(this,ex.Message+"\n"+logPath);}};
            launch.Click+=delegate{Process.Start(new ProcessStartInfo(Path.Combine(Setup.Root,"App","FrankensteinTI.exe")){UseShellExecute=true});Close();};
            action.Click+=async delegate{await Run();};Controls.AddRange(new Control[]{eyebrow,title,status,desktop,action,launch,log,rail});
            FormClosing+=delegate(object s,FormClosingEventArgs e){if(running)e.Cancel=true;};
        }
        async Task Run()
        {
            if(Convert.ToString(action.Tag)=="done"){Close();return;}
            if(running)return;running=true;action.Enabled=false;desktop.Enabled=false;
            log.Visible=true;log.Enabled=false;launch.Visible=false;title.Text=uninstall?"Removendo a central...":"Atualizando sua central...";
            string phase="Aguardar encerramento do aplicativo";bool deployed=false;
            try
            {
                status.Text="Conferindo arquivos e preparando a instalação...";
                await Task.Run(delegate
                {
                    using(var gate=AppShutdown.Acquire(Setup.Root,message=>BeginInvoke((Action)delegate{status.Text=message;})))
                    {
                        try
                        {
                            // Arquivos travados de módulos ainda abertos impedem a troca; a versão anterior é preservada.
                            if(uninstall){phase="Remover arquivos do aplicativo";Deployment.RemoveApp(Setup.Root);}
                            else
                            {
                                phase="Extrair e substituir arquivos do aplicativo";
                                string payload=Path.Combine(Path.GetTempPath(),"FrankensteinTI-"+Guid.NewGuid().ToString("N")+".zip");
                                try { using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload"))using(var file=File.Create(payload))stream.CopyTo(file);Deployment.Install(Setup.Root,payload,PackageInfo.Sha256);deployed=true; }
                                finally { if(File.Exists(payload))try{File.Delete(payload);}catch(IOException){} }
                            }
                            phase="Registrar instalação e criar atalhos";
                            // Keep the gate until finalization; COM must run on the STA UI thread.
                            Invoke((Action)delegate{
                                if(uninstall){Setup.Shortcut(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),false);Setup.Shortcut(Environment.GetFolderPath(Environment.SpecialFolder.Programs),false);Registry.CurrentUser.DeleteSubKeyTree(Setup.RegPath,false);}
                                else{Setup.Register();Setup.Shortcut(Environment.GetFolderPath(Environment.SpecialFolder.Programs),true);if(desktop.Checked)Setup.Shortcut(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),true);}
                            });
                        }
                        finally{gate.ReleaseMutex();}
                    }
                });
                // COM de atalhos é executado na thread STA da interface.
                if(uninstall)
                {
                    title.Text="Aplicativo removido.";status.Text="Seus dados e as cópias anteriores foram preservados em:\r\n"+Setup.Root;action.Text="Fechar";
                }
                else
                {
                    title.Text="Instalação concluída.";
                    status.Text="Frankenstein TI 0.6.0 instalado.\r\n\r\nUse o botão Atualizações dentro da central para buscar novas versões. Históricos e temas são preservados nas atualizações.";log.Visible=false;launch.Visible=true;launch.BringToFront();action.Text="Concluir";
                }
                action.Enabled=true;action.Tag="done";
            }
            catch(Exception e){logPath=Setup.LogFailure(Setup.Root,phase,e);title.Text=deployed?"Finalização pendente.":"Operação não concluída.";status.Text=(deployed?"Os arquivos foram atualizados, mas a finalização falhou.\r\n":"")+"Etapa: "+phase+"\r\n"+e.GetBaseException().Message;log.Visible=true;log.Enabled=logPath!=null;log.BringToFront();action.Text="Tentar novamente";action.Enabled=true;desktop.Enabled=!uninstall;}
            finally{running=false;}
        }
    }
}
