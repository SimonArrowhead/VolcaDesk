namespace VolcaDesk;

// Lista może objąć wszystkich 200 sampli i 16 patternów. Decyzje pozostają widoczne przy przewijaniu.
sealed class BankConflictDialog:Form {
    internal readonly DataGridView Differences=new();
    internal readonly Button Copy=new(){Text="Zapisz kopię",DialogResult=DialogResult.OK};
    internal readonly Button Replace=new(){Text="Nadpisz oryginał",DialogResult=DialogResult.Yes};
    internal readonly Button Keep=new(){Text="Nic nie rób",DialogResult=DialogResult.Cancel};
    readonly Font headingFont;
    internal BankConflictDialog(BankConflict conflict,UiLanguage language=UiLanguage.Polish){
        string T(string key)=>UiText.Translate(language,key);
        Text="VolcaDesk  •  "+T("Porównanie biblioteki");
        Copy.Text=T(Copy.Text);Replace.Text=T(Replace.Text);Keep.Text=T(Keep.Text);
        AutoScaleDimensions=new(96,96);
        AutoScaleMode=AutoScaleMode.Dpi;
        StartPosition=FormStartPosition.CenterParent;
        ShowIcon=ShowInTaskbar=MinimizeBox=false;
        BackColor=SystemColors.Window;
        Font=SystemFonts.MessageBoxFont!;
        headingFont=new(Font.FontFamily,12,FontStyle.Bold);
        ClientSize=new(760,Math.Clamp(315+conflict.Items.Count*36,370,570));
        MinimumSize=new(570,340);

        var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=7,Padding=new Padding(18,14,18,14)};
        for(int i=0;i<7;i++)body.RowStyles.Add(i==4?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.AutoSize));
        body.ColumnStyles.Add(new(SizeType.Percent,100));
        Controls.Add(body);
        Label Line(string text)=>new(){Text=text,UseMnemonic=false,AutoSize=true,Dock=DockStyle.Fill,
            Margin=new Padding(0,0,0,5),ForeColor=SystemColors.WindowText};
        var heading=Line(T("Lokalna biblioteka różni się od pobranej z Volki"));
        heading.Font=headingFont;
        body.Controls.Add(heading);
        body.Controls.Add(Line(T("Ta biblioteka ma już lokalną kopię. W pamięci programu masz teraz wersję z Volki.")));
        body.Controls.Add(new TextBox{ReadOnly=true,Text=conflict.Path,Dock=DockStyle.Fill,TabStop=false,
            Margin=new Padding(0,0,0,12),BackColor=SystemColors.Control,BorderStyle=BorderStyle.FixedSingle});
        body.Controls.Add(Line($"{T("Różnice między wersjami")} ({conflict.Items.Count})"));
        var grid=Differences;
        grid.Dock=DockStyle.Fill;
        grid.Margin=new Padding(0,0,0,10);
        grid.ReadOnly=true;
        grid.AllowUserToAddRows=grid.AllowUserToDeleteRows=grid.AllowUserToResizeRows=false;
        grid.RowHeadersVisible=false;
        grid.MultiSelect=false;
        grid.SelectionMode=DataGridViewSelectionMode.FullRowSelect;
        grid.BackgroundColor=SystemColors.Window;
        grid.BorderStyle=BorderStyle.FixedSingle;
        grid.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor=SystemColors.ControlLight;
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
        var actions=new FlowLayoutPanel{FlowDirection=FlowDirection.RightToLeft,AutoSize=true,Dock=DockStyle.Fill,
            WrapContents=false,Margin=new Padding(0,6,0,0)};
        foreach(var button in new[]{Keep,Replace,Copy}){
            button.AutoSize=true;
            button.Padding=new Padding(12,5,12,5);
            button.Margin=new Padding(7,0,0,0);
            button.UseVisualStyleBackColor=true;
            actions.Controls.Add(button);
        }
        body.Controls.Add(actions);
        AcceptButton=CancelButton=Keep;
        ActiveControl=Keep;
        Shown+=(_,_)=>{grid.ClearSelection();Keep.Focus();};
    }
    protected override void Dispose(bool disposing){
        if(disposing)headingFont?.Dispose();
        base.Dispose(disposing);
    }
}
