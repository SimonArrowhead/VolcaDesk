namespace VolcaDesk;

// Lista może objąć wszystkich 200 sampli i 16 patternów. Decyzje pozostają widoczne przy przewijaniu.
sealed class BankConflictDialog:SkinnedDialog {
    internal readonly DataGridView Differences=new();
    internal readonly Button Copy,Replace,Keep;
    internal BankConflictDialog(BankConflict conflict,UiLanguage language=UiLanguage.Polish,Appearance theme=Appearance.Classic):base(theme,language){
        string T(string key)=>UiText.Translate(language,key);
        SuspendLayout();
        Copy=new DeckKey(Skin,true){Text=T("Zapisz kopię"),DialogResult=DialogResult.OK};
        Replace=new DeckKey(Skin){Text=T("Nadpisz oryginał"),DialogResult=DialogResult.Yes};
        Keep=new DeckKey(Skin){Text=T("Nic nie rób"),DialogResult=DialogResult.Cancel};
        ClientSize=new(760,Math.Clamp(315+conflict.Items.Count*36,370,570));
        MinimumSize=new(610,386);

        var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=7,Padding=new Padding(18,14,18,14)};
        for(int i=0;i<7;i++)body.RowStyles.Add(i==4?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.AutoSize));
        body.ColumnStyles.Add(new(SizeType.Percent,100));
        Controls.Add(body);
        Label Line(string text)=>new(){Text=text,UseMnemonic=false,AutoSize=true,Dock=DockStyle.Fill,
            Margin=new Padding(0,0,0,5),ForeColor=Skin.Text};
        var heading=Line(T("Lokalna biblioteka różni się od pobranej z Volki"));
        heading.Font=HeadingFont;
        body.Controls.Add(heading);
        body.Controls.Add(Line(T("Ta biblioteka ma już lokalną kopię. W pamięci programu masz teraz wersję z Volki.")));
        body.Controls.Add(new TextBox{ReadOnly=true,Text=conflict.Path,Dock=DockStyle.Fill,TabStop=false,
            Margin=new Padding(0,0,0,12),BackColor=Skin.Stripe,ForeColor=Skin.Text,BorderStyle=BorderStyle.FixedSingle});
        body.Controls.Add(Line($"{T("Różnice między wersjami")} ({conflict.Items.Count})"));
        var grid=Differences;
        grid.Dock=DockStyle.Fill;
        grid.Margin=new Padding(0,0,0,10);
        grid.ReadOnly=true;
        grid.AllowUserToAddRows=grid.AllowUserToDeleteRows=grid.AllowUserToResizeRows=false;
        grid.RowHeadersVisible=false;
        grid.MultiSelect=false;
        grid.SelectionMode=DataGridViewSelectionMode.FullRowSelect;
        grid.BackgroundColor=Skin.Body;
        grid.EnableHeadersVisualStyles=false;
        grid.ColumnHeadersDefaultCellStyle.BackColor=Skin.Stripe;
        grid.ColumnHeadersDefaultCellStyle.ForeColor=Skin.Accent;
        grid.ColumnHeadersDefaultCellStyle.Font=Strong;
        grid.DefaultCellStyle.BackColor=Skin.Body;
        grid.DefaultCellStyle.ForeColor=Skin.Text;
        grid.AlternatingRowsDefaultCellStyle.BackColor=Skin.Stripe;
        grid.DefaultCellStyle.SelectionBackColor=Skin.Selection;
        grid.DefaultCellStyle.SelectionForeColor=Skin.Highlight;
        grid.BorderStyle=BorderStyle.FixedSingle;
        grid.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor=Skin.Line;
        grid.DefaultCellStyle.WrapMode=DataGridViewTriState.True;
        grid.DefaultCellStyle.Padding=new Padding(5,5,5,5);
        grid.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells;
        grid.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=T("Pozycja"),AutoSizeMode=DataGridViewAutoSizeColumnMode.AllCells,
            SortMode=DataGridViewColumnSortMode.NotSortable,DefaultCellStyle=new(){WrapMode=DataGridViewTriState.False}});
        grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=T("Różnice   •   plik na komputerze → Volca"),
            AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill,SortMode=DataGridViewColumnSortMode.NotSortable});
        foreach(var item in conflict.Items)grid.Rows.Add(item.Position,item.Description);
        body.Controls.Add(grid);
        body.Controls.Add(Line(T("Możesz zapisać wersję z Volki w nowym pliku lub zastąpić nią oryginał. Przy nadpisaniu program zachowa poprzednią wersję jako .vdesk.bak. Dane na Volce pozostaną bez zmian.")));
        var actions=new TableLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=new Padding(0,6,0,0)};
        actions.ColumnStyles.Add(new(SizeType.Percent,100));
        actions.ColumnStyles.Add(new(SizeType.AutoSize));
        actions.ColumnStyles.Add(new(SizeType.AutoSize));
        foreach(var button in new[]{Keep,Replace,Copy}){
            button.Anchor=AnchorStyles.Left;
            button.AutoSize=true;
            button.Padding=new Padding(12,5,12,5);
            button.Margin=new Padding(button==Keep?0:7,0,0,0);
            actions.Controls.Add(button);
        }
        body.Controls.Add(actions);
        AcceptButton=CancelButton=Keep;
        ActiveControl=Keep;
        Shown+=(_,_)=>{grid.ClearSelection();Keep.Focus();};
        Frame(T("Porównanie biblioteki"),true);
        ResumeLayout(true);
    }
}
