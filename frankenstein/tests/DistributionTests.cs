using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using FrankensteinTI;
using FrankensteinSetup;

internal static class DistributionTests
{
    static int passed;
    static void Assert(bool condition,string name){if(!condition)throw new Exception(name);passed++;Console.WriteLine("OK: "+name);}
    static bool Reject(Action action){try{action();return false;}catch{return true;}}
    static IEnumerable<Control> Tree(Control root){foreach(Control child in root.Controls){yield return child;foreach(var nested in Tree(child))yield return nested;}}
    [STAThread] public static int Main(string[] args)
    {
        if(args[0]=="--shutdown-fixture")return ShutdownFixture(args);
        if(args[0]=="--release-fixture"){
            using(var gate=new System.Threading.Mutex(false,args[1]))using(var ready=System.Threading.EventWaitHandle.OpenExisting(args[2])){gate.WaitOne();gate.ReleaseMutex();ready.Set();System.Threading.Thread.Sleep(1500);return 0;}
        }
        try { Run(Path.GetFullPath(args[0]));Console.WriteLine(passed+" testes de distribuição/interface aprovados.");return 0; }
        catch(Exception e){Console.WriteLine("FALHOU: "+e);return 1;}
    }
    static int ShutdownFixture(string[] args)
    {
        Application.EnableVisualStyles();
        using(var gate=new System.Threading.Mutex(false,args[1]))using(var ready=System.Threading.EventWaitHandle.OpenExisting(args[2]))using(var form=new MainWindow(true))using(var timer=new Timer())
        {
            gate.WaitOne();
            try{
                form.Shown+=delegate{Session.Begin("Trabalho de teste",false);timer.Interval=1500;timer.Tick+=delegate{timer.Stop();Session.End("Concluído","");};timer.Start();ready.Set();};
                Application.Run(form);return 0;
            }finally{gate.ReleaseMutex();}
        }
    }
    static string Zip(string root,string name,string version)
    {
        string folder=Path.Combine(root,name);Directory.CreateDirectory(folder);
        File.Copy(typeof(DistributionTests).Assembly.Location,Path.Combine(folder,"FrankensteinTI.exe"));
        File.WriteAllText(Path.Combine(folder,"version.txt"),version);
        File.WriteAllText(Path.Combine(folder,"integridade.json"),"{}");
        var hashes=Directory.GetFiles(folder).ToDictionary(f=>Path.GetFileName(f),f=>Deployment.Hash(f));
        File.WriteAllText(Path.Combine(folder,"package-files.json"),new JavaScriptSerializer().Serialize(hashes));
        string zip=folder+".zip";ZipFile.CreateFromDirectory(folder,zip);return zip;
    }
    static UpdateManifest Manifest(){return new UpdateManifest{Product="FrankensteinTI",Version="0.2.0.0",InstallerUrl="https://github.com/ti1gustavoalves-crypto/Otimizar-windows/releases/download/frankenstein-v0.2.0/InstalarFrankensteinTI.exe",Sha256=new string('A',64),Size=2000000};}
    static void Run(string root)
    {
        Directory.CreateDirectory(root);
        string transientFile=Path.Combine(root,"locked.txt");File.WriteAllText(transientFile,"preservar");
        var heldFile=new FileStream(transientFile,FileMode.Open,FileAccess.Read,FileShare.Read);
        var releaseFile=System.Threading.Tasks.Task.Run(()=>{System.Threading.Thread.Sleep(300);heldFile.Dispose();});
        Deployment.RetryFileOperation(()=>{using(var probe=new FileStream(transientFile,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}},transientFile,3000);releaseFile.Wait();Assert(File.ReadAllText(transientFile)=="preservar","bloqueio temporário é aguardado sem alterar conteúdo");
        using(var held=new FileStream(transientFile,FileMode.Open,FileAccess.Read,FileShare.Read)){
            string message="";try{Deployment.RetryFileOperation(()=>{using(var probe=new FileStream(transientFile,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}},transientFile,150);}catch(IOException ex){message=ex.Message;}
            Assert(message.Contains(transientFile),"bloqueio persistente identifica arquivo e encerra tentativa limitada");
        }
        int nonSharingAttempts=0;Assert(Reject(()=>Deployment.RetryFileOperation(()=>{nonSharingAttempts++;throw new IOException("Outro erro");},transientFile,1000))&&nonSharingAttempts==1,"erros não relacionados a compartilhamento não são repetidos");
        string maintenanceRoot=Path.Combine(root,"maintenance"),maintenanceSource=Path.Combine(root,"setup.bin");File.WriteAllText(maintenanceSource,"primeiro instalador");string firstMaintenance=Deployment.PublishMaintenance(maintenanceRoot,maintenanceSource);
        using(var held=new FileStream(firstMaintenance,FileMode.Open,FileAccess.Read,FileShare.Read))Assert(Deployment.PublishMaintenance(maintenanceRoot,maintenanceSource)==firstMaintenance,"manutenção idêntica em uso é reutilizada sem sobrescrita");
        File.WriteAllText(maintenanceSource,"segundo instalador");string nextMaintenance=Deployment.PublishMaintenance(maintenanceRoot,maintenanceSource);Assert(firstMaintenance!=nextMaintenance&&File.ReadAllText(firstMaintenance)=="primeiro instalador","nova manutenção preserva executável da versão anterior");
        string first=Zip(root,"first","first"),second=Zip(root,"second","second"),install=Path.Combine(root,"installed");
        Deployment.Install(install,first,Deployment.Hash(first));Assert(File.ReadAllText(Path.Combine(install,"App","version.txt"))=="first","instalação inicial em pasta isolada");
        Directory.CreateDirectory(Path.Combine(install,"Dados"));File.WriteAllText(Path.Combine(install,"Dados","interface.json"),"tema gamer");
        string optimizer=Path.Combine(install,"App","modules","optimizer","Dados do Otimizador");Directory.CreateDirectory(optimizer);File.WriteAllText(Path.Combine(optimizer,"backup.txt"),"preservar");
        Deployment.Install(install,second,Deployment.Hash(second));
        Assert(File.ReadAllText(Path.Combine(install,"App","version.txt"))=="second","atualização troca os arquivos");
        Assert(File.ReadAllText(Path.Combine(install,"Dados","interface.json"))=="tema gamer","preferências e dados externos preservados");
        Assert(File.ReadAllText(Path.Combine(install,"App","modules","optimizer","Dados do Otimizador","backup.txt"))=="preservar","backups do otimizador preservados");
        Assert(Directory.GetDirectories(install,"previous-*").Length==1,"versão anterior mantida");
        Assert(Reject(()=>Deployment.Install(install,first,Deployment.Hash(first),true)),"falha de troca simulada é reportada");
        Assert(File.ReadAllText(Path.Combine(install,"App","version.txt"))=="second","rollback recupera a versão vigente");
        Assert(Reject(()=>Deployment.Install(install,first,new string('0',64))),"pacote com hash incorreto bloqueado");
        Assert(Reject(()=>Deployment.Under(root,"..\\outside.exe")),"extração fora do destino bloqueada");
        Assert(Reject(()=>Deployment.Under(root,"file:stream")),"fluxos alternativos NTFS bloqueados");
        string hostile=Path.Combine(root,"hostile.zip");using(var zip=ZipFile.Open(hostile,ZipArchiveMode.Create)){using(var writer=new StreamWriter(zip.CreateEntry("../escape.txt").Open()))writer.Write("x");}
        Assert(Reject(()=>Deployment.Extract(hostile,Path.Combine(root,"extract"))),"ZIP com caminho malicioso bloqueado");
        File.AppendAllText(Path.Combine(root,"first","version.txt"),"tampered");Assert(Reject(()=>Deployment.Verify(Path.Combine(root,"first"))),"arquivo adulterado no payload bloqueado");
        Deployment.RemoveApp(install);Assert(!Directory.Exists(Path.Combine(install,"App"))&&File.Exists(Path.Combine(install,"Dados","interface.json")),"desinstalação remove app e preserva dados");
        Assert(Directory.GetDirectories(Path.Combine(install,"Dados"),"Otimizador-*").Length==1,"desinstalação arquiva dados do otimizador");
        var manifest=Manifest();Distribution.Validate(manifest);Assert(true,"manifesto do produto e repositório corretos aceito");
        manifest.InstallerUrl=manifest.InstallerUrl.Replace("https:","http:");Assert(Reject(()=>Distribution.Validate(manifest)),"download HTTP bloqueado");
        manifest=Manifest();manifest.InstallerUrl=manifest.InstallerUrl.Replace("github.com","github.com.example.com");Assert(Reject(()=>Distribution.Validate(manifest)),"domínio enganoso bloqueado");
        manifest=Manifest();manifest.Product="Other";Assert(Reject(()=>Distribution.Validate(manifest)),"manifesto de outro produto bloqueado");
        manifest=Manifest();manifest.Sha256="123";Assert(Reject(()=>Distribution.Validate(manifest)),"checksum malformado bloqueado");
        manifest=Manifest();manifest.Version="9.0.0.0";Assert(Reject(()=>Distribution.Validate(manifest)),"URL divergente da versão bloqueada");
        using(var source=new MemoryStream(new byte[100]))using(var target=new MemoryStream())Assert(Reject(()=>Distribution.CopyLimited(source,target,50,null)),"download com tamanho excessivo interrompido");
        using(var source=new MemoryStream(new byte[70000]))using(var target=new MemoryStream()){Distribution.CopyDownload(source,target,70000,null);Assert(target.Length==70000,"regressão: download sem callback de progresso não gera referência nula");}
        int percent=0;using(var source=new MemoryStream(new byte[70000]))using(var target=new MemoryStream()){Distribution.CopyDownload(source,target,70000,p=>percent=p);Assert(percent==100&&target.Length==70000,"download com progresso termina em 100%");}
        using(var source=new MemoryStream(new byte[100]))using(var target=new MemoryStream())Assert(Reject(()=>Distribution.CopyDownload(source,target,50,null)),"download sem progresso mantém limite de tamanho");
        Assert(Style.Themes.Length==5&&Style.Themes.Select(p=>p.Name).Distinct().Count()==5,"cinco temas disponíveis");
        Assert(Style.Themes.First(p=>p.Name=="Minecraft").LargeRadius<Style.Themes.First(p=>p.Name=="Gamer").LargeRadius,"formas respeitam a identidade de cada tema");
        foreach(var p in Style.Themes){Assert(Contrast(p.Text,p.Surface)>=4.5&&Contrast(p.Muted,p.Surface)>=4.5&&Contrast(p.Accent,p.Bg)>=4.5,"contraste de texto e ação: "+p.Name);}
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        using(var embedded=new CodexPerformanceOptimizer.MainFormV2(null,false,true,false)){
            embedded.AttachWorkspace(true);Assert(embedded.WorkspaceQueriesEnabled,"consultas de inicialização e sistema habilitadas na interface integrada");embedded.StopWorkspace();
        }
        using(var form=new MainWindow(true))
        {
            form.Show();
            Assert(form.FormBorderStyle==FormBorderStyle.None,"janela sem barra padrão do Windows");
            Assert(Tree(form).OfType<SidebarButton>().Count()==7&&Tree(form).OfType<SidebarButton>().All(b=>!char.IsDigit(b.Text.FirstOrDefault())),"sete destinos com ícones substituem a sequência numérica");
            form.Navigate("Início");Assert(form.CurrentPageTitle=="Visão geral"&&form.ContextBarHeight==0,"novo cabeçalho apresenta a página sem faixa vazia");
            form.Navigate("Navegadores");Assert(form.ContextBarHeight>0,"subnavegação especializada ocupa faixa própria");
            form.Navigate("Programas");Assert(form.ContextBarHeight==0,"faixa contextual desaparece fora do grupo");
            foreach(var p in Style.Themes)form.PreviewTheme(p,Path.Combine(root,"tema-"+p.Name+".png"),new Size(1440,900));
            Assert(form.Controls.Find("BrandName",true).Cast<Control>().Single().ForeColor==Style.Current.Text,"marca acompanha o contraste do tema atual");
            form.PreviewTheme(Style.Themes[1],Path.Combine(root,"tema-minimo.png"),new Size(1120,760));
            foreach(string section in new[]{"Programas","Navegadores","Desempenho","Manutenção","Sistema","Atualizações do PC","Recuperação","Windows e apps","Ferramentas técnicas","Histórico","Diagnóstico","Diagnóstico geral","Aparência"}){
                form.Navigate(section);form.PreviewTheme(Style.Themes[0],Path.Combine(root,"workspace-"+section+".png"),new Size(1440,900));
                if(section=="Desempenho")Assert(!Tree(form).OfType<Label>().Any(l=>l.Parent is CodexPerformanceOptimizer.DashboardPanel&&l.BackColor==Style.Bg),"textos do painel não viram blocos opacos");
                if(section=="Diagnóstico geral"){var care=Application.OpenForms.OfType<CareCenter>().First();care.ShowFindings(new List<Finding>{new Finding{Level="Atenção",Title="Espaço C:",Evidence="12% livre - exemplo de diagnóstico",Advice="Revise arquivos e simule a limpeza antes de remover dados.",Route="Manutenção"},new Finding{Level="Indisponível",Title="Temperatura do processador",Evidence="Nenhum sensor compatível ativo.",Advice="Confira um provedor de sensores compatível.",Route="Sistema"}},"Exemplo de validação");}
                Assert(Application.OpenForms.Cast<Form>().Count(f=>f.TopLevel)==1,"mesma janela: "+section);
                form.PreviewTheme(Style.Themes[4],Path.Combine(root,"claro-minimo-"+section+".png"),new Size(1120,760));
                form.PreviewTheme(Style.Themes[1],Path.Combine(root,"minecraft-minimo-"+section+".png"),new Size(1120,760));
            }
            form.Close();
        }
        Assert(true,"cinco temas renderizados e navegação validada no tamanho mínimo");
        Assert(Catalog.All().All(m=>m.Native&&!m.File.EndsWith(".exe")),"catálogo sem executáveis legados");
        Assert(Session.Begin("Teste isolado",false)&&!Session.Begin("Concorrente",false),"operações concorrentes bloqueadas entre áreas");
        Session.End("Teste concluído",root);Assert(!Session.Busy,"bancada liberada após a operação");
        Assert(Session.AcquireAsync("Primeira",false).Result,"fila inicia a primeira operação");
        var queued=Session.AcquireAsync("Segunda",false);var removed=Session.AcquireAsync("Remover",false);
        Assert(!queued.IsCompleted&&!removed.IsCompleted&&Session.PendingCount==2,"fila aguarda conclusão sem sobrepor operações");
        var pending=Session.Snapshot().First(r=>r.Name=="Remover");Assert(Session.Cancel(pending.Id)&&!removed.Result,"cancelar pendente impede execução");
        Assert(!Session.Snapshot().First(r=>r.Id==pending.Id).CanCancel,"registro concluído não oferece cancelamento");
        Session.End("Concluído","primeira");Assert(queued.Result&&Session.Busy&&Session.PendingCount==0,"fim promove exatamente a próxima tarefa");
        bool cancelled=false;Session.SetCancellation(()=>cancelled=true);Assert(Session.Cancel(Session.Snapshot()[0].Id)&&cancelled&&Session.Busy,"cancelamento ativo é cooperativo e mantém exclusão até finalizar");
        Session.End("Cancelado","");
        Session.Begin("Atualização pendente",false,false);var abandoned=Session.AcquireAsync("Não executar",false);Session.ClosingForUpdate=true;
        Assert(!abandoned.Result&&!Session.AcquireAsync("Bloqueado",false).Result,"atualização cancela fila e recusa novos trabalhos");Session.End("Concluído","");Session.ClosingForUpdate=false;
        Assert(Protection.RequiresCheckpoint("Executando correções...")&&Protection.RequiresCheckpoint("Restaurando drivers...")&&!Protection.RequiresCheckpoint("Atualizando duplicados...")&&!Protection.RequiresCheckpoint("Lendo hardware..."),"proteção distingue consulta de alteração");
        Assert(Reject(()=>Protection.EnsureCheckpoint(s=>new CodexPerformanceOptimizer.CommandExecution{ExitCode=0,Output="Nenhum ponto criado"})),"reparo bloqueado mesmo com exit zero sem ponto confirmado");
        Assert(Reject(()=>Protection.EnsureCheckpoint(s=>new CodexPerformanceOptimizer.CommandExecution{ExitCode=1,Output="RESTORE_POINT_OK:1"})),"erro do Windows bloqueia operação apesar de marcador");
        int checkpointCalls=0;Protection.EnsureCheckpoint(s=>{checkpointCalls++;return new CodexPerformanceOptimizer.CommandExecution{ExitCode=0,Output="RESTORE_POINT_OK:77"};});Protection.EnsureCheckpoint(s=>{checkpointCalls++;return new CodexPerformanceOptimizer.CommandExecution{ExitCode=0,Output="RESTORE_POINT_OK:77"};});
        Assert(checkpointCalls==2,"ponto confirmado é verificado e reutilizado na sessão");
        int queries=0;var diagnosticRows=Diagnostics.Scan(System.Threading.CancellationToken.None,(script,timeout,token)=>{queries++;if(queries==2)return new CodexPerformanceOptimizer.CommandExecution{ExitCode=-1,TimedOut=true};if(queries==3)return new CodexPerformanceOptimizer.CommandExecution{ExitCode=0,Output="invalid"};return new CodexPerformanceOptimizer.CommandExecution{ExitCode=0,Output="FRANKENSTEIN_RESULT:"+Convert.ToBase64String(Encoding.UTF8.GetBytes("[{\"Level\":\"Informação\",\"Title\":\"Consulta\",\"Evidence\":\"Dado de teste\",\"Advice\":\"Revisar\",\"Route\":\"Sistema\"}]"))};});
        Assert(queries==7&&diagnosticRows.Count==7&&diagnosticRows.Count(f=>f.Level=="Indisponível")==2,"timeout ou resposta inválida de um provedor não interrompe as demais consultas");
        using(var stop=new System.Threading.CancellationTokenSource()){stop.Cancel();int calls=0;Assert(Reject(()=>Diagnostics.Scan(stop.Token,(s,t,c)=>{calls++;return null;}))&&calls==0,"diagnóstico cancelado não inicia consultas");}
        Assert(!Distribution.AllowedEndpoint(new Uri("https://github.com.evil.test/a"))&&!Distribution.AllowedEndpoint(new Uri("http://github.com/a"))&&!Distribution.AllowedEndpoint(new Uri("https://user@github.com/a"))&&Distribution.AllowedEndpoint(new Uri("https://release-assets.githubusercontent.com/a?token=x")),"redirecionamentos aceitam somente hosts HTTPS autorizados");
        int attempts=0;Distribution.RetryTransfer(()=>{attempts++;if(attempts==1)throw new System.Net.WebException("interrompido",System.Net.WebExceptionStatus.ReceiveFailure);},System.Threading.CancellationToken.None,null);Assert(attempts==2,"falha transitória repete transferência");
        attempts=0;Assert(Reject(()=>Distribution.RetryTransfer(()=>{attempts++;throw new InvalidDataException("checksum inválido");},System.Threading.CancellationToken.None,null))&&attempts==1,"erro de integridade não é repetido como falha de rede");
        using(var cancelledToken=new System.Threading.CancellationTokenSource()){cancelledToken.Cancel();attempts=0;Assert(Reject(()=>Distribution.RetryTransfer(()=>attempts++,cancelledToken.Token,null))&&attempts==0,"download cancelado não inicia transferência");}
        using(var cancelTransfer=new System.Threading.CancellationTokenSource()){bool recognized=false;try{Distribution.RetryTransfer(()=>{cancelTransfer.Cancel();throw new IOException("stream fechado");},cancelTransfer.Token,null);}catch(OperationCanceledException){recognized=true;}Assert(recognized,"fechamento de stream pelo cancelamento é reconhecido como cancelamento");}
        var proxy=new ProxyBackup{Values=new List<ProxyValue>{new ProxyValue{Name="ProxyEnable",Kind="DWord",Value="1"},new ProxyValue{Name="ProxyServer",Kind="String",Value="proxy.example:8080"},new ProxyValue{Name="ProxyOverride",Kind="String",Value="<local>"},new ProxyValue{Name="AutoConfigURL",Kind="String",Value=""}}};ProxyRecovery.Validate(proxy);Assert(true,"backup de proxy validado sem alterar Registro");proxy.Values[0].Name="UnexpectedValue";Assert(Reject(()=>ProxyRecovery.Validate(proxy)),"backup de proxy não pode escrever valores arbitrários");
        string pdf=Path.Combine(root,"relatorio-teste.pdf");PdfReport.Save(pdf,"Atendimento técnico",string.Join("\r\n",Enumerable.Range(1,110).Select(i=>"Verificação "+i+": ação, conexão, recuperação; conteúdo longo (teste) \\ acentos: ç ã é ó. "+new string('x',95))));
        Assert(File.ReadAllText(pdf).StartsWith("%PDF-1.4")&&int.Parse(System.Text.RegularExpressions.Regex.Match(File.ReadAllText(pdf),@"/Count (\d+)").Groups[1].Value)>1,"relatório PDF com acentos e múltiplas páginas gerado");
        Assert(AppShutdown.Matches(Path.Combine(root,"App","FrankensteinTI.exe"),Path.Combine(root,"App","FrankensteinTI.exe"),1,1),"fechamento seleciona caminho e sessão exatos");
        Assert(!AppShutdown.Matches(Path.Combine(root,"OutraCopia","FrankensteinTI.exe"),Path.Combine(root,"App","FrankensteinTI.exe"),1,1),"outra cópia do aplicativo não é encerrada");
        Assert(!AppShutdown.Matches(Path.Combine(root,"App","FrankensteinTI.exe"),Path.Combine(root,"App","FrankensteinTI.exe"),2,1),"outra sessão do Windows não é encerrada");
        string gateName="Local\\FrankensteinTI-Test-"+Guid.NewGuid().ToString("N");
        using(var gate=AppShutdown.Acquire(root,s=>{},gateName,400)){Assert(true,"instalação sem aplicativo aberto adquire exclusão");gate.ReleaseMutex();}
        using(var ready=new System.Threading.ManualResetEvent(false))using(var release=new System.Threading.ManualResetEvent(false)){
            var worker=System.Threading.Tasks.Task.Run(delegate{using(var held=new System.Threading.Mutex(false,gateName)){held.WaitOne();ready.Set();release.WaitOne();held.ReleaseMutex();}});
            ready.WaitOne();try{Assert(Reject(()=>AppShutdown.Acquire(root,s=>{},gateName,400)),"timeout cancela atualização sem forçar encerramento");}finally{release.Set();worker.Wait();}
        }
        using(var form=new MainWindow(true)){
            form.Show();Session.Begin("Operação simulada",false);form.RequestUpdateClose();Application.DoEvents();
            Assert(!form.IsDisposed&&Session.Busy,"pedido de atualização aguarda operação ativa");
            Assert(!Session.Begin("Nova operação",false),"pedido de atualização bloqueia novos trabalhos");
            Session.End("Concluído",root);Application.DoEvents();Assert(form.IsDisposed,"aplicativo fecha automaticamente ao concluir operação");
        }
        Session.ClosingForUpdate=false;
        using(var form=new MainWindow(true)){form.Show();form.RequestUpdateClose();Assert(form.IsDisposed,"aplicativo ocioso fecha para atualização");}
        Session.ClosingForUpdate=false;
        string childRoot=Path.Combine(root,"running-app"),childExe=Path.Combine(childRoot,"App","FrankensteinTI.exe");Directory.CreateDirectory(Path.GetDirectoryName(childExe));File.Copy(typeof(DistributionTests).Assembly.Location,childExe);
        string readyName="Local\\FrankensteinTI-Ready-"+Guid.NewGuid().ToString("N");
        using(var ready=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,readyName))
        using(var process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(childExe,"--shutdown-fixture "+gateName+" "+readyName){UseShellExecute=false,CreateNoWindow=true})){
            try{
                Assert(ready.WaitOne(15000),"processo de teste iniciou e registrou trabalho ativo");
                using(var gate=AppShutdown.Acquire(childRoot,s=>{},gateName,15000)){Assert(process.HasExited&&process.ExitCode==0,"instalador fecha processo real pelo protocolo após concluir trabalho");gate.ReleaseMutex();}
            }finally{if(!process.HasExited){process.CloseMainWindow();process.WaitForExit(10000);}}
        }
        string releasedReady="Local\\FrankensteinTI-Released-"+Guid.NewGuid().ToString("N");
        using(var ready=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,releasedReady))
        using(var process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(childExe,"--release-fixture "+gateName+" "+releasedReady){UseShellExecute=false,CreateNoWindow=true})){
            Assert(ready.WaitOne(15000),"processo de teste liberou mutex mas permanece vivo");
            using(var gate=AppShutdown.Acquire(childRoot,s=>{},gateName,10000)){Assert(process.HasExited&&process.ExitCode==0,"regressão: mutex livre não dispensa aguardar saída real do processo");gate.ReleaseMutex();}
        }
    }
    static double L(Color c){Func<byte,double> f=x=>{double s=x/255.0;return s<=0.04045?s/12.92:Math.Pow((s+0.055)/1.055,2.4);};return .2126*f(c.R)+.7152*f(c.G)+.0722*f(c.B);}
    static double Contrast(Color a,Color b){double x=L(a),y=L(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);}
}
