using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FrankensteinTI
{
    internal sealed class MainWindow : Form
    {
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
        static readonly uint updateCloseMessage=RegisterWindowMessage("FrankensteinTI.CloseForUpdate.v1");
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window,int message,IntPtr w,IntPtr l);
        readonly Dictionary<string,Button> navigation=new Dictionary<string,Button>();
        readonly Dictionary<string,Form> workspaces=new Dictionary<string,Form>();
        Panel canvas,contextHost;Label status,pageTitle,pageDescription,breadcrumb;Button updates;string section="Início";
        CodexPerformanceOptimizer.MainFormV2 optimizer;
        readonly bool preview;
        internal string CurrentPageTitle {get{return pageTitle==null?"":pageTitle.Text;}}
        internal int ContextBarHeight {get{return contextHost==null?0:contextHost.Height;}}
        public MainWindow(bool preview=false)
        {
            this.preview=preview;Text="Frankenstein TI";FormBorderStyle=FormBorderStyle.None;Size=new Size(1440,900);MinimumSize=new Size(1120,760);StartPosition=FormStartPosition.CenterScreen;
            BackColor=Style.Bg;ForeColor=Style.Text;Font=new Font(Style.FontName,10);Padding=new Padding(2);AutoScaleMode=AutoScaleMode.Dpi;
            try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
            Build();Session.Changed+=OnSessionChanged;
            FormClosing+=delegate(object s,FormClosingEventArgs e){if(Session.Busy){e.Cancel=true;MessageBox.Show(this,"Conclua ou cancele a operação em andamento antes de fechar.","Operação em andamento");}};
            FormClosed+=delegate{Session.Changed-=OnSessionChanged;if(optimizer!=null)optimizer.StopWorkspace();foreach(var view in workspaces.Values)view.Dispose();};
            Shown+=async delegate{NativeCorners.Apply(this);Navigate("Início");if(!preview)await CheckUpdates(false);};
        }
        void OnSessionChanged(){if(IsDisposed)return;if(InvokeRequired){BeginInvoke((Action)OnSessionChanged);return;}status.Text=Session.Status;if(Session.ClosingForUpdate&&!Session.Busy)BeginInvoke((Action)Close);}
        internal void RequestUpdateClose(){Session.ClosingForUpdate=true;status.Text="Atualização aguardando a conclusão da operação. O aplicativo fechará automaticamente.";if(!Session.Busy)Close();}
        void Build()
        {
            var rail=new Panel{Dock=DockStyle.Left,Width=232,BackColor=Style.Sidebar,Padding=new Padding(14,0,14,0)};
            var logo=new Panel{Location=new Point(20,24),Size=new Size(48,48)};logo.Paint+=delegate(object s,PaintEventArgs e){Brand.Draw(e.Graphics,logo.ClientRectangle,Style.Mint,Style.Sidebar);};
            var name=Style.Label("FRANKENSTEIN",11.5f,Style.Text,true);name.Name="BrandName";name.SetBounds(80,27,140,26);
            var cap=Style.Label("TI  /  WORKBENCH",7.5f,Style.Mint,true);cap.SetBounds(81,55,136,20);
            var railLine=new Panel{Location=new Point(18,101),Size=new Size(196,1),BackColor=Style.Border};
            var navLabel=Style.Label("NAVEGAÇÃO",7.5f,Style.Muted,true);navLabel.SetBounds(20,118,180,18);rail.Controls.AddRange(new Control[]{logo,name,cap,railLine,navLabel});
            int y=146;
            string[] labels={"Início","Diagnóstico","Cuidados","Programas","Ferramentas TI","Atendimentos","Aparência"};
            NavIcon[] icons={NavIcon.Home,NavIcon.Diagnose,NavIcon.Care,NavIcon.Programs,NavIcon.Tools,NavIcon.Service,NavIcon.Theme};
            for(int i=0;i<labels.Length;i++){
                string key=labels[i];var b=new SidebarButton(key,icons[i]);b.SetBounds(14,y,204,46);b.Click+=delegate{Navigate(key);};navigation.Add(key,b);rail.Controls.Add(b);y+=52;
            }
            var foot=new Panel{Dock=DockStyle.Bottom,Height=126,Padding=new Padding(4,8,4,12)};
            updates=Style.Button("Buscar atualização");updates.Dock=DockStyle.Top;updates.Height=38;updates.Font=new Font(Style.FontName,8.5f,FontStyle.Bold);updates.Click+=async delegate{await CheckUpdates(true);};
            var version=Style.Label("VERSÃO  0.6.0\n"+(CodexPerformanceOptimizer.Optimizer.IsAdministrator()?"SESSÃO ADMINISTRATIVA":"USUÁRIO PADRÃO"),7.5f,Style.Muted,true);version.Dock=DockStyle.Bottom;version.Height=44;foot.Controls.Add(updates);foot.Controls.Add(version);rail.Controls.Add(foot);

            var close=Style.Button("×");close.AccessibleName="Fechar aplicativo";close.SetBounds(102,18,34,34);close.Font=new Font("Segoe UI",15);close.Click+=delegate{Close();};
            var max=Style.Button("□");max.AccessibleName="Maximizar ou restaurar";max.SetBounds(62,18,34,34);max.Click+=delegate{ToggleMaximize();};
            var min=Style.Button("−");min.AccessibleName="Minimizar";min.SetBounds(22,18,34,34);min.Click+=delegate{WindowState=FormWindowState.Minimized;};
            var chrome=new Panel{Dock=DockStyle.Right,Width=154};chrome.Controls.AddRange(new Control[]{min,max,close});
            var top=new Panel{Dock=DockStyle.Top,Height=92,Padding=new Padding(30,14,0,8),BackColor=Style.Bg};
            breadcrumb=Style.Label("FRANKENSTEIN  /  INÍCIO",7.5f,Style.Mint,true);breadcrumb.SetBounds(30,13,650,18);
            pageTitle=Style.Label("Visão geral",19,Style.Text,true);pageTitle.SetBounds(28,34,650,31);
            pageDescription=Style.Label("Sua central integrada de diagnóstico e suporte.",9,Style.Muted);pageDescription.SetBounds(30,67,780,18);
            foreach(var label in new[]{breadcrumb,pageTitle,pageDescription}){label.MouseDown+=Drag;label.DoubleClick+=delegate{ToggleMaximize();};}
            top.MouseDown+=Drag;top.DoubleClick+=delegate{ToggleMaximize();};top.Controls.AddRange(new Control[]{breadcrumb,pageTitle,pageDescription,chrome});
            contextHost=new Panel{Dock=DockStyle.Top,Height=0,Padding=new Padding(28,3,28,7),BackColor=Style.Bg};
            var bottom=new Panel{Dock=DockStyle.Bottom,Height=34,Padding=new Padding(30,7,16,2),BackColor=Style.Bg};status=Style.Label(Session.Status,8,Style.Muted);status.Dock=DockStyle.Fill;status.Cursor=Cursors.Hand;status.Click+=delegate{Navigate("Atendimentos");};bottom.Controls.Add(status);
            canvas=new Panel{Dock=DockStyle.Fill,Padding=new Padding(28,12,28,18),BackColor=Style.Bg};
            var body=new Panel{Dock=DockStyle.Fill,BackColor=Style.Bg};body.Controls.Add(canvas);body.Controls.Add(bottom);body.Controls.Add(contextHost);body.Controls.Add(top);Controls.Add(body);Controls.Add(rail);
        }
        void Drag(object s,MouseEventArgs e){if(e.Button!=MouseButtons.Left)return;ReleaseCapture();SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);}
        void ToggleMaximize(){MaximizedBounds=Screen.FromHandle(Handle).WorkingArea;WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;}
        protected override void WndProc(ref Message m){if((uint)m.Msg==updateCloseMessage){RequestUpdateClose();return;}base.WndProc(ref m);if(m.Msg==0x84&&WindowState==FormWindowState.Normal){Point p=PointToClient(new Point(unchecked((short)(long)m.LParam),unchecked((short)((long)m.LParam>>16))));bool l=p.X<7,r=p.X>Width-8,t=p.Y<7,b=p.Y>Height-8;if(t&&l)m.Result=(IntPtr)13;else if(t&&r)m.Result=(IntPtr)14;else if(b&&l)m.Result=(IntPtr)16;else if(b&&r)m.Result=(IntPtr)17;else if(l)m.Result=(IntPtr)10;else if(r)m.Result=(IntPtr)11;else if(t)m.Result=(IntPtr)12;else if(b)m.Result=(IntPtr)15;}}
        internal void Navigate(string key)
        {
            section=key;string root=RootFor(key);UpdateHeader(key,root);ClearContext();
            foreach(var p in navigation){var sb=p.Value as SidebarButton;if(sb!=null){sb.Selected=p.Key==root;sb.Invalidate();}else{p.Value.BackColor=p.Key==root?Style.Selected:Style.Sidebar;p.Value.ForeColor=p.Key==root?Style.Mint:Style.Muted;}}
            foreach(Control c in canvas.Controls.Cast<Control>().ToArray()){canvas.Controls.Remove(c);if(!(c is Form))c.Dispose();else c.Hide();}
            if(key=="Início"||key=="Visão geral"){BuildHome();return;}if(key=="Aparência"){BuildAppearance();return;}
            Form view;
            if(key=="Diagnóstico"||key=="Diagnóstico geral"||key=="Atendimentos"||key=="Histórico"){
                if(!workspaces.TryGetValue("care",out view)){view=new CareCenter(Navigate){TopLevel=false,FormBorderStyle=FormBorderStyle.None,Dock=DockStyle.Fill};workspaces["care"]=view;}
                if(key=="Diagnóstico"||key=="Diagnóstico geral")((CareCenter)view).SelectDiagnosis();else ((CareCenter)view).SelectTasks();
            }else if(key=="Cuidados"||key=="Desempenho"||key=="Manutenção"||key=="Sistema"||key=="Atualizações do PC"||key=="Recuperação"){
                if(optimizer==null){IntegratedStyle.EnginePalette();optimizer=new CodexPerformanceOptimizer.MainFormV2(null,false,true,false);optimizer.AttachWorkspace(!preview);workspaces["optimizer"]=optimizer;}
                optimizer.SelectWorkspace(key=="Cuidados"||key=="Desempenho"?0:key=="Manutenção"?1:key=="Atualizações do PC"?2:key=="Sistema"?3:4,!preview);view=optimizer;
            }else if(!workspaces.TryGetValue(key,out view)){
                if(key=="Programas")view=new CentralInstalacaoTI.MainForm();
                else if(key=="Navegadores")view=new NavegadorSOS.MainForm();
                else view=new NativeWorkspace(key=="Ferramentas TI"||key=="Ferramentas técnicas");
                view.TopLevel=false;view.FormBorderStyle=FormBorderStyle.None;view.MinimumSize=Size.Empty;view.Dock=DockStyle.Fill;workspaces[key]=view;
            }
            view.Dock=DockStyle.Fill;canvas.Controls.Add(view);IntegratedStyle.Apply(view);view.Show();
            if(root=="Diagnóstico"&&key!="Diagnóstico")AddContextBar(new[]{"Diagnóstico geral","Navegadores","Windows e apps","Sistema"});
            else if(view==optimizer)AddContextBar(new[]{"Desempenho","Manutenção","Atualizações do PC","Recuperação"});
        }
        void UpdateHeader(string key,string root)
        {
            breadcrumb.Text="FRANKENSTEIN  /  "+root.ToUpperInvariant()+(root==key?"":"  /  "+key.ToUpperInvariant());
            pageTitle.Text=key=="Início"||key=="Visão geral"?"Visão geral":key;
            var descriptions=new Dictionary<string,string>{{"Início","Tudo o que você precisa para entender, cuidar e preparar este computador."},{"Diagnóstico","Investigue sintomas antes de decidir o que alterar."},{"Diagnóstico geral","Uma leitura ampla de hardware, armazenamento, rede e eventos do Windows."},{"Navegadores","Encontre interferências, falhas de conexão e problemas de inicialização."},{"Windows e apps","Consulte integridade, componentes e aplicativos do sistema."},{"Sistema","Hardware, inicialização, integridade e configurações avançadas."},{"Cuidados","Saúde em tempo real e um plano técnico revisável."},{"Desempenho","Indicadores ao vivo e fila guiada de atendimento."},{"Manutenção","Limpeza e reparos com proteção e histórico."},{"Atualizações do PC","Windows, drivers e programas reunidos para revisão."},{"Recuperação","Backups, reversões e registros de proteção."},{"Programas","Catálogo organizado para instalação em lote."},{"Ferramentas TI","Rotinas corporativas integradas à mesma bancada."},{"Atendimentos","Fila, histórico, relatórios e recuperação."},{"Histórico","Consulte procedimentos e resultados anteriores."},{"Aparência","Escolha uma identidade completa para a bancada."}};
            string text;pageDescription.Text=descriptions.TryGetValue(key,out text)?text:"Ferramentas integradas de suporte técnico.";
        }
        void ClearContext(){contextHost.Controls.Clear();contextHost.Height=0;}
        string RootFor(string key)
        {
            if(key=="Visão geral")return "Início";
            if(key=="Diagnóstico geral"||key=="Navegadores"||key=="Windows e apps"||key=="Sistema")return "Diagnóstico";
            if(key=="Desempenho"||key=="Manutenção"||key=="Atualizações do PC"||key=="Recuperação")return "Cuidados";
            if(key=="Ferramentas técnicas")return "Ferramentas TI";
            if(key=="Histórico")return "Atendimentos";
            return key;
        }
        void AddContextBar(string[] destinations)
        {
            contextHost.Height=52;var tools=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,BackColor=Style.Bg,Margin=Padding.Empty};
            foreach(string name in destinations){string destination=name;var button=Style.Button(name);button.Width=name.Length>16?166:134;button.Height=38;button.Margin=new Padding(0,0,9,0);button.Font=new Font(Style.FontName,8.5f,section==name?FontStyle.Bold:FontStyle.Regular);button.BackColor=section==name?Style.Selected:Style.Surface;button.ForeColor=section==name?Style.Mint:Style.Text;button.Click+=delegate{Navigate(destination);};tools.Controls.Add(button);}
            contextHost.Controls.Add(tools);
        }
        void BuildHome()
        {
            var page=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(0,0,6,0),BackColor=Style.Bg};canvas.Controls.Add(page);
            var overview=new TableLayoutPanel{Dock=DockStyle.Top,Height=232,ColumnCount=2,RowCount=1,BackColor=Style.Bg,Margin=Padding.Empty};overview.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,68));overview.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,32));
            var hero=new Atmosphere{Hero=true,Dock=DockStyle.Fill,BackColor=Style.Surface,Padding=new Padding(32),Margin=new Padding(0,0,10,0)};
            var tag=Style.Label("CENTRAL DE SUPORTE",8,Style.Mint,true);tag.SetBounds(32,27,420,20);
            var title=Style.Label("Uma bancada.\nTodas as respostas.",27,Style.Text,true);title.SetBounds(29,57,570,86);
            var sub=Style.Label("Diagnóstico, manutenção e preparação trabalhando como um único sistema.",10,Style.Muted);sub.SetBounds(32,164,620,38);hero.Controls.AddRange(new Control[]{tag,title,sub});overview.Controls.Add(hero,0,0);
            var health=new SurfacePanel{Dock=DockStyle.Fill,BackColor=Style.Surface,Padding=new Padding(24),Margin=new Padding(10,0,0,0)};
            var pulse=Style.Label("●  BANCADA DISPONÍVEL",8,Style.Mint,true);pulse.Dock=DockStyle.Top;pulse.Height=28;
            var healthTitle=Style.Label("Pronto para o próximo atendimento.",15,Style.Text,true);healthTitle.Dock=DockStyle.Top;healthTitle.Height=58;
            var healthText=Style.Label(CodexPerformanceOptimizer.Optimizer.IsAdministrator()?"Permissões administrativas confirmadas.":"Algumas ações pedirão elevação.",9,Style.Muted);healthText.Dock=DockStyle.Top;healthText.Height=50;
            var diagnose=Style.Button("Iniciar diagnóstico",true);diagnose.Dock=DockStyle.Bottom;diagnose.Height=42;diagnose.Click+=delegate{Navigate("Diagnóstico");};health.Controls.Add(diagnose);health.Controls.Add(healthText);health.Controls.Add(healthTitle);health.Controls.Add(pulse);overview.Controls.Add(health,1,0);
            var flows=new TableLayoutPanel{Dock=DockStyle.Top,Height=218,ColumnCount=3,RowCount=1,Padding=new Padding(0,18,0,8),BackColor=Style.Bg};
            for(int i=0;i<3;i++)flows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33.333f));
            AddFlow(flows,0,"INVESTIGAR","Entenda o problema","Evidências de hardware, discos, sensores, rede e eventos críticos.","Diagnóstico");
            AddFlow(flows,1,"CUIDAR","Recupere o fôlego","Saúde ao vivo, manutenção guiada e ações protegidas.","Cuidados");
            AddFlow(flows,2,"PREPARAR","Deixe tudo pronto","Programas, ferramentas corporativas e instalação em lote.","Programas");
            var activity=new SurfacePanel{Dock=DockStyle.Top,Height=132,Padding=new Padding(24,19,24,18),BackColor=Style.Surface};
            var a=Style.Label("ATIVIDADE RECENTE",8,Style.Mint,true);a.Dock=DockStyle.Top;a.Height=25;
            var journal=new Engine(AppDomain.CurrentDomain.BaseDirectory,Path.Combine(Distribution.DataRoot,"Execucoes"));var last=journal.History().FirstOrDefault();
            var b=Style.Label(last==null?"Nenhum atendimento registrado nesta instalação.":last.Name,14,Style.Text,true);b.Dock=DockStyle.Top;b.Height=34;
            var actions=new Panel{Dock=DockStyle.Fill,BackColor=Style.Surface};
            var c=Style.Label(last==null?"Os próximos procedimentos aparecerão aqui com resultado e horário.":last.Status+"  ·  "+last.Started,9.5f,Style.Muted);c.Dock=DockStyle.Fill;
            var history=Style.Button("Abrir atendimentos");history.Dock=DockStyle.Right;history.Width=178;history.Click+=delegate{Navigate("Atendimentos");};actions.Controls.Add(c);actions.Controls.Add(history);activity.Controls.Add(actions);activity.Controls.Add(b);activity.Controls.Add(a);
            page.Controls.Add(activity);page.Controls.Add(flows);page.Controls.Add(overview);
        }
        void AddFlow(TableLayoutPanel table,int column,string step,string title,string text,string destination)
        {
            var card=new SurfacePanel{Dock=DockStyle.Fill,BackColor=Style.Surface,Margin=new Padding(column==0?0:9,0,column==2?0:9,0),Padding=new Padding(21,17,21,16)};
            var label=Style.Label(step,7.5f,Style.Mint,true);label.Dock=DockStyle.Top;label.Height=25;
            var headline=Style.Label(title,13,Style.Text,true);headline.Dock=DockStyle.Top;headline.Height=36;
            var detail=Style.Label(text,9,Style.Muted);detail.Dock=DockStyle.Fill;
            var action=Style.Button("Explorar  →");action.Dock=DockStyle.Bottom;action.Height=36;action.Click+=delegate{Navigate(destination);};card.Controls.Add(detail);card.Controls.Add(headline);card.Controls.Add(label);card.Controls.Add(action);table.Controls.Add(card,column,0);
        }
        void BuildAppearance()
        {
            var list=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(0,4,0,0),BackColor=Style.Bg};canvas.Controls.Add(list);
            string[] descriptions={"Grafite industrial, energia verde e superfícies profundas.","Terra, pedra, blocos e tipografia de terminal.","Contraste violeta, neon e movimento de arena.","Ciano técnico, circuitos e precisão de laboratório.","Luz natural, contraste sóbrio e leitura prolongada."};
            for(int i=0;i<Style.Themes.Length;i++){
                Palette palette=Style.Themes[i];var card=new Atmosphere{Preview=palette,Width=346,Height=238,BackColor=palette.Surface,Margin=new Padding(0,0,18,18),Padding=new Padding(22)};
                var title=Style.Label(palette.Name,18,palette.Text,true);title.SetBounds(22,20,295,34);
                var badge=Style.Label(palette==Style.Current?"ATIVO":"TEMA",7,palette.Accent,true);badge.TextAlign=ContentAlignment.MiddleRight;badge.SetBounds(255,24,66,22);
                var description=Style.Label(descriptions[i],9.5f,palette.Muted);description.SetBounds(22,68,295,48);
                var swatches=new Panel{Location=new Point(22,125),Size=new Size(295,24),BackColor=Color.Transparent};
                Color[] colors={palette.Bg,palette.Surface,palette.Border,palette.Accent,palette.Amber};for(int s=0;s<colors.Length;s++){var chip=new Panel{BackColor=colors[s],Location=new Point(s*36,2),Size=new Size(28,20)};VisualShape.Round(chip,palette.SmallRadius);swatches.Controls.Add(chip);}
                var button=Style.Button(palette==Style.Current?"Tema em uso":"Aplicar tema");button.BackColor=palette.Accent;button.ForeColor=palette.Bg;button.SetBounds(22,174,295,42);button.Click+=delegate{ChangeTheme(palette,true);};card.Controls.AddRange(new Control[]{title,badge,description,swatches,button});list.Controls.Add(card);
            }
        }
        void ChangeTheme(Palette p,bool save){if(save)Style.SaveTheme(p);Style.ApplyTheme(this,p);var brandName=Controls.Find("BrandName",true).FirstOrDefault();if(brandName!=null)brandName.ForeColor=p.Text;IntegratedStyle.EnginePalette();foreach(var form in workspaces.Values)IntegratedStyle.Apply(form);Navigate(section);}
        void BuildHistory()
        {
            var grid=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false};
            grid.Columns.Add("time","Data");grid.Columns.Add("name","Operação");grid.Columns.Add("status","Resultado");grid.RowTemplate.Height=45;grid.ColumnHeadersHeight=40;
            var engine=new Engine(AppDomain.CurrentDomain.BaseDirectory,Path.Combine(Distribution.DataRoot,"Execucoes"));foreach(var run in engine.History()){int row=grid.Rows.Add(run.Started,run.Name,string.IsNullOrEmpty(run.Ended)?"Sem encerramento registrado":run.Status);grid.Rows[row].Tag=run;}
            grid.CellDoubleClick+=delegate(object s,DataGridViewCellEventArgs e){if(e.RowIndex>=0){var r=(RunRecord)grid.Rows[e.RowIndex].Tag;MessageBox.Show(this,r.Status+"\n\n"+r.Detail+"\n\n"+r.Folder,r.Name);}};IntegratedStyle.Apply(grid);canvas.Controls.Add(grid);
        }
        async Task CheckUpdates(bool manual)
        {
            if(!updates.Enabled)return;if(manual&&Session.Busy){MessageBox.Show(this,"Conclua a operação atual antes de atualizar.");return;}updates.Enabled=false;
            try
            {
                var manifest=await Task.Run(()=>Distribution.Check());
                bool available=new Version(manifest.Version)>Distribution.Current;
                updates.Text=available?"Nova versão disponível":"Verificar atualização";
                if(!manual)return;
                if(!available){MessageBox.Show(this,"Versão atual: "+Distribution.Current.ToString(3));return;}
                if(File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"portable.mode"))){if(MessageBox.Show(this,"Nova versão portátil disponível. Baixe o ZIP, feche o aplicativo e extraia em uma pasta nova. Copie a pasta Dados para preservar o histórico e os temas. Abrir a versão no GitHub?","Atualização portátil",MessageBoxButtons.OKCancel)==DialogResult.OK)Process.Start(new ProcessStartInfo("https://github.com/ti1gustavoalves-crypto/Otimizar-windows/releases/tag/frankenstein-v"+new Version(manifest.Version).ToString(3)){UseShellExecute=true});return;}
                if(MessageBox.Show(this,manifest.Notes+"\n\nBaixar a versão "+manifest.Version+" e abrir o instalador?","Atualização",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
                if(!Session.Begin("Atualização do Frankenstein"))return;
                try
                {
                    string file;
                    using(var cancellation=new System.Threading.CancellationTokenSource()){
                        Session.SetCancellation(cancellation.Cancel);
                        var progress=new Progress<int>(value=>{if(!IsDisposed)Session.Report("Baixando atualização",value);});
                        var stage=new Progress<string>(message=>{if(!IsDisposed)Session.Report(message);});
                        file=await Task.Run(()=>Distribution.Download(manifest,value=>((IProgress<int>)progress).Report(value),cancellation.Token,message=>((IProgress<string>)stage).Report(message)));
                        cancellation.Token.ThrowIfCancellationRequested();Session.SetCancellation(null);
                    }
                    Process.Start(new ProcessStartInfo(file){UseShellExecute=true});
                    Session.ClosingForUpdate=true;
                    Session.End("Instalador aberto",file);Close();
                }
                catch(OperationCanceledException){Session.End("Download cancelado","O instalador não foi aberto.");}
                catch(Exception ex){Session.End("Falha na atualização",ex.ToString());throw;}
            }
            catch(Exception ex){Program.LogException(ex);if(manual)MessageBox.Show(this,ex.Message,"Atualização não concluída");else updates.Text="Atualizações · offline";}
            finally{if(!IsDisposed){updates.Enabled=true;status.Text=Session.Status;}}
        }
        internal void PreviewTheme(Palette p,string path,Size size){Size=size;ChangeTheme(p,false);PerformLayout();Application.DoEvents();using(var bitmap=new Bitmap(Width,Height)){DrawToBitmap(bitmap,ClientRectangle);bitmap.Save(path);}if(navigation["Aparência"].Bottom>updates.Parent.Top)throw new Exception("Navegação sobreposta ao rodapé.");}
    }
}
