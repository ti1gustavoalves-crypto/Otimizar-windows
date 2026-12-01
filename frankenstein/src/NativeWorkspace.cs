using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace FrankensteinTI
{
    internal sealed class NativeWorkspace : Form
    {
        readonly Engine engine=new Engine(AppDomain.CurrentDomain.BaseDirectory,Path.Combine(Distribution.DataRoot,"Execucoes"));
        readonly ListBox choices=new ListBox{Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,ItemHeight=52,DrawMode=DrawMode.OwnerDrawFixed,IntegralHeight=false};
        Label title,mode;TextBox detail;Button run;Module selected;
        public NativeWorkspace(bool technical)
        {
            BackColor=Style.Bg;var all=Catalog.All().Where(m=>m.Native&&(technical?m.Group=="Softwares técnicos":m.Group!="Softwares técnicos")).ToList();
            choices.DisplayMember="Name";foreach(var item in all)choices.Items.Add(item);
            choices.DrawItem+=delegate(object sender,DrawItemEventArgs e){if(e.Index<0)return;bool active=(e.State&DrawItemState.Selected)!=0;using(var b=new SolidBrush(active?Style.Selected:Style.Surface))e.Graphics.FillRectangle(b,e.Bounds);if(active)using(var b=new SolidBrush(Style.Mint))e.Graphics.FillRectangle(b,e.Bounds.X,e.Bounds.Y+8,3,e.Bounds.Height-16);var item=(Module)choices.Items[e.Index];TextRenderer.DrawText(e.Graphics,item.Name,new Font(Style.FontName,9.5f,active?FontStyle.Bold:FontStyle.Regular),new Rectangle(e.Bounds.X+16,e.Bounds.Y+7,e.Bounds.Width-25,22),active?Style.Mint:Style.Text,TextFormatFlags.EndEllipsis);TextRenderer.DrawText(e.Graphics,item.Changes?"AÇÃO PROTEGIDA":"SOMENTE LEITURA",new Font(Style.FontName,7f),new Rectangle(e.Bounds.X+16,e.Bounds.Y+29,e.Bounds.Width-25,17),Style.Muted,TextFormatFlags.EndEllipsis);};
            var navigationCard=new SurfacePanel{Dock=DockStyle.Left,Width=286,BackColor=Style.Surface,Padding=new Padding(12,14,12,12)};
            var listTitle=Style.Label(technical?"ROTINAS CORPORATIVAS":"DIAGNÓSTICOS DO WINDOWS",7.5f,Style.Mint,true);listTitle.Dock=DockStyle.Top;listTitle.Height=36;navigationCard.Controls.Add(choices);navigationCard.Controls.Add(listTitle);

            var body=new Panel{Dock=DockStyle.Fill,Padding=new Padding(22,0,0,0),BackColor=Style.Bg};
            var card=new SurfacePanel{Dock=DockStyle.Fill,BackColor=Style.Surface,Padding=new Padding(28,24,28,24)};
            mode=Style.Label("",7.5f,Style.Mint,true);mode.Dock=DockStyle.Top;mode.Height=24;
            title=Style.Label("",22,Style.Text,true);title.Dock=DockStyle.Top;title.Height=58;
            var explain=Style.Label("O QUE ESTA ROTINA FAZ",7.5f,Style.Muted,true);explain.Dock=DockStyle.Top;explain.Height=28;
            detail=new TextBox{Dock=DockStyle.Fill,ReadOnly=true,Multiline=true,BorderStyle=BorderStyle.None,ScrollBars=ScrollBars.Vertical,BackColor=Style.Surface,ForeColor=Style.Muted,Font=new Font(Style.FontName,10.5f),Margin=Padding.Empty};
            var footer=new Panel{Dock=DockStyle.Bottom,Height=58,Padding=new Padding(0,12,0,0),BackColor=Style.Surface};
            var note=Style.Label("Todas as execuções ficam registradas em Atendimentos.",8,Style.Muted);note.Dock=DockStyle.Fill;note.TextAlign=ContentAlignment.MiddleLeft;
            run=Style.Button("Iniciar",true);run.Dock=DockStyle.Right;run.Width=250;run.Click+=async delegate{await Execute();};footer.Controls.Add(note);footer.Controls.Add(run);
            card.Controls.Add(detail);card.Controls.Add(explain);card.Controls.Add(title);card.Controls.Add(mode);card.Controls.Add(footer);body.Controls.Add(card);Controls.Add(body);Controls.Add(navigationCard);
            choices.SelectedIndexChanged+=delegate{selected=(Module)choices.SelectedItem;if(selected==null)return;title.Text=selected.Name;mode.Text=selected.Changes?"AÇÃO COM PONTO DE RESTAURAÇÃO":"DIAGNÓSTICO SOMENTE LEITURA";detail.Text=selected.Details;run.Text=selected.Changes?"Revisar e executar":"Executar diagnóstico";};if(all.Count>0)choices.SelectedIndex=0;
        }
        async System.Threading.Tasks.Task Execute()
        {
            if(selected==null||!run.Enabled)return;var module=selected;var request=new Dictionary<string,object>();bool started=false;
            try{
                if(module.Mode=="NxSet")using(var dialog=new NxDialog()){if(dialog.ShowDialog(this)!=DialogResult.OK)return;request["Server"]=dialog.Server;request["Scope"]=dialog.Scope;module.Admin=dialog.Scope=="Machine";}
                if(module.Mode=="NxRestore")using(var picker=new OpenFileDialog{Title="Selecione nx-backup.json",Filter="Backup NX|nx-backup.json",InitialDirectory=engine.Data}){if(picker.ShowDialog(this)!=DialogResult.OK)return;request["Backup"]=picker.FileName;var data=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(picker.FileName));module.Admin=Convert.ToString(data["Scope"])=="Machine";}
                if(module.Mode=="LabX")using(var picker=new OpenFileDialog{Filter="Instalador LabX|LabXBundle.exe",CheckFileExists=true}){if(picker.ShowDialog(this)!=DialogResult.OK)return;request["Installer"]=picker.FileName;request["InstallerHash"]=Engine.Hash(picker.FileName);}
                if(module.Changes&&MessageBox.Show(this,module.Details+"\n\nDeseja executar?","Revisar operação",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
                run.Enabled=false;choices.Enabled=false;detail.Text="Aguardando a fila de tarefas...";
                if(!await Session.AcquireAsync(module.Name,false))return;started=true;
                if(module.Changes)await System.Threading.Tasks.Task.Run(()=>Protection.EnsureCheckpoint());
                var result=await engine.Execute(module,request,s=>{detail.Text=s;Session.Report(s);});detail.Text=result.Status+"\r\n\r\n"+result.Detail+"\r\n\r\nRelatórios: "+result.Folder;
                Session.End(result.Status,result.Folder);
                started=false;
            }catch(Exception e){detail.Text="Falha: "+e.Message;if(started)Session.End("Falha",e.Message);}
            finally{run.Enabled=true;choices.Enabled=true;}
        }
    }
}
