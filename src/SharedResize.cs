using Edge=VolcaDesk.DeckWindow.Edge;
namespace VolcaDesk;

sealed partial class Workspace {
    const Edge Sides=Edge.Left|Edge.Right,Ends=Edge.Top|Edge.Bottom;

    // Zapamiętaj układ na początku gestu. Dla rogu znajdź sąsiadów na każdej osi osobno.
    internal SharedBorder? BeginResize(DeckWindow source,Edge edges){
        var moves=new Dictionary<DeckWindow,Edge>{{source,edges}};
        void Collect(bool width){
            Edge first=width?Edge.Left:Edge.Top,last=width?Edge.Right:Edge.Bottom,axis=first|last;
            if((edges & axis)==0)return;
            var group=new List<DeckWindow>{source};
            for(int i=0;i<group.Count;i++){
                var current=group[i];
                var side=moves[current] & axis;
                int start=width?current.Left:current.Top,end=width?current.Right:current.Bottom;
                foreach(var other in windows){
                    var prior=moves.GetValueOrDefault(other);
                    if(!other.Floating || (prior & axis)!=0 || !Touch(current.Bounds,other.Bounds))continue;
                    int a=width?other.Left:other.Top,b=width?other.Right:other.Bottom;
                    // Śledź tylko chwytany brzeg. Po drugiej stronie styku ten sam
                    // odcinek jest końcem sąsiada, wzdłuż obwodu jest jego początkiem.
                    Edge next;
                    if(side.HasFlag(first) && a==start)next=first;
                    else if(side.HasFlag(last) && b==end)next=last;
                    else if(side.HasFlag(first) && b==start)next=last;
                    else if(side.HasFlag(last) && a==end)next=first;
                    else continue;
                    // Zwinięty pasek przekazuje przesunięcie do panelu po drugiej stronie.
                    if(!width && other.RolledUp)next=Ends;
                    moves[other]=prior|next;
                    group.Add(other);
                }
            }
        }
        Collect(true);Collect(false);
        if(moves.Count==1)return null;

        // Przy wspólnej górze lub dole ekranik po osiągnięciu limitu wysokości
        // może dalej jechać z krawędzią. Resztę ruchu przejmuje panel w jego kolumnie.
        var outer=moves.GetValueOrDefault(Main) & Ends;
        DeckWindow? partner=null;
        if(outer is Edge.Top or Edge.Bottom &&
            moves.Count(p=>(p.Value & Ends)==outer)>1 &&
            !moves.Any(p=>(p.Value & Ends)==(Ends^outer))){
            partner=windows.FirstOrDefault(w=>w.Floating && !w.RolledUp && w.Left==Main.Left && w.Right==Main.Right &&
                (outer==Edge.Top?w.Top==Main.Bottom:w.Bottom==Main.Top) && (moves.GetValueOrDefault(w)&Ends)==0);
            if(partner!=null)moves.TryAdd(partner,0);
        }
        return new SharedBorder(source,edges,moves,partner);
    }

    internal sealed class SharedBorder {
        readonly DeckWindow source;
        readonly Edge edges;
        readonly Rectangle original;
        readonly record struct Member(DeckWindow Panel,Rectangle Start,Edge Move){
            internal int Width(int dx)=>Start.Width+(Move.HasFlag(Edge.Left)?-dx:Move.HasFlag(Edge.Right)?dx:0);
        }
        readonly Member[] panels;
        readonly DeckWindow? partner;
        internal Rectangle DragStart {get;}
        internal SharedBorder(DeckWindow source,Edge edges,Dictionary<DeckWindow,Edge> moves,DeckWindow? partner){
            this.source=source;
            this.edges=edges;
            original=source.Bounds;
            this.partner=partner;
            DragStart=source is Desk && partner!=null?Rectangle.Union(original,partner.Bounds):original;
            panels=moves.OrderBy(p=>p.Key.Top).Select(p=>new Member(p.Key,p.Key.Bounds,p.Value)).ToArray();
        }
        internal bool Moves(DeckWindow panel,bool width)=>(!width && panel==partner) ||
            panels.Any(p=>p.Panel==panel && (p.Move & (width?Sides:Ends))!=0);
        internal void Resize(Rectangle target,bool free){
            if(free){
                foreach(var (panel,start,_) in panels)panel.Bounds=panel==source?target:start;
                return;
            }
            int dx=edges.HasFlag(Edge.Left)?target.Left-original.Left:target.Right-original.Right;
            int dy=edges.HasFlag(Edge.Top)?target.Top-original.Top:target.Bottom-original.Bottom;
            // Jeden dozwolony ruch dla wszystkich okien po obu stronach granicy.
            int up=int.MaxValue,down=int.MaxValue;
            foreach(var (panel,start,move) in panels){
                int spareX=start.Width-panel.MinimumSize.Width,spareY=start.Height-panel.MinimumSize.Height;
                if(move.HasFlag(Edge.Left))dx=Math.Min(dx,spareX);
                if(move.HasFlag(Edge.Right))dx=Math.Max(dx,-spareX);
                if(panel is Desk && partner!=null)
                    spareY+=panels.Single(m=>m.Panel==partner).Start.Height-partner.MinimumSize.Height;
                if((move & Ends)==Edge.Top)down=Math.Min(down,spareY);
                if((move & Ends)==Edge.Bottom)up=Math.Min(up,spareY);
            }
            int? split=null;
            foreach(var member in panels){
                if(member.Panel is not Desk main || (member.Move & Ends)==0)continue;
                bool topEdge=member.Move.HasFlag(Edge.Top);
                if(partner!=null){
                    int delta=Math.Clamp(dy,-up,down);
                    int planned=member.Start.Height+(topEdge?-delta:delta);
                    int fit=Math.Clamp(planned,main.MinimumSize.Height,main.DisplayLimit(member.Width(dx)));
                    split=topEdge?member.Start.Top+delta+fit:member.Start.Bottom+delta-fit;
                    break;
                }
                // Przy ruchu rogu sąsiad na minimum może zablokować dalsze zwężanie
                // ekranika. Uwzględnij to samo zaokrąglenie do piksela co w DisplayLimit.
                int height=member.Start.Height-(topEdge?down:up);
                if(main.DisplayLimit(member.Width(dx))<height){
                    int width=(int)Math.Ceiling((height-.5)*main.Design.Width/main.Design.Height);
                    if(main.DisplayLimit(width)<height)width++;
                    dx=member.Move.HasFlag(Edge.Left)?member.Start.Width-width:width-member.Start.Width;
                }
                int growth=main.DisplayLimit(member.Width(dx))-member.Start.Height;
                if(topEdge)up=Math.Min(up,growth);
                else down=Math.Min(down,growth);
            }
            dy=Math.Clamp(dy,-up,down);
            foreach(var member in panels){
                var (panel,start,move)=member;
                int left=start.Left+(move.HasFlag(Edge.Left)?dx:0);
                int top=start.Top+(move.HasFlag(Edge.Top)?dy:0);
                int bottom=start.Bottom+(move.HasFlag(Edge.Bottom)?dy:0);
                // Przy zwężeniu kolumny zmienia się też wysokość ekranika lub paska.
                foreach(var (above,before,_) in panels){
                    if(before.Bottom==start.Top && (before.Left==start.Left || before.Right==start.Right)){
                        top=above.Bottom;
                        break;
                    }
                }
                if(split is int boundary && (panel is Desk || panel==partner)){
                    if((panel is Desk)==edges.HasFlag(Edge.Top))bottom=boundary;
                    else top=boundary;
                }
                int width=member.Width(dx);
                int height=panel.RolledUp?panel.RolledHeight(width):bottom-top;
                panel.Bounds=new(left,top,width,height);
            }
        }
    }
}
