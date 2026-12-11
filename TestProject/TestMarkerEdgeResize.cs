extern alias studio;

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetroDevStudio.Formats;
using StudioMapProject = studio::RetroDevStudio.Formats.MapProject;
using MapEditor = studio::RetroDevStudio.Documents.MapEditor;



namespace TestProject
{
  /// <summary>
  /// Resizing the ONE selected marker by dragging one of its sides (or a
  /// corner) on the map canvas: the cursor over a side, the width of the grip
  /// in screen pixels at every zoom level, the snapping to whole grid squares,
  /// the limits (one square, the map border, the next marker of the layer),
  /// and the undo - one step for a whole drag, none for a hover or a click.
  ///
  /// Everything runs a REAL MapEditor (handles created, never Show()n) and
  /// raises the real mouse events of the map canvas, so the Designer wiring is
  /// under test too. Where a side is on screen is never worked out by the
  /// test with the editor's drawing arithmetic: it is read off the editor's
  /// own mouse-to-map conversion, one client pixel at a time (CanvasMap).
  /// </summary>
  [TestClass]
  public class TestMarkerEdgeResize
  {
    // ---------------------------------------------------------------- harness

    /// <summary>
    /// One map of MapWidth x MapHeight grid squares with the markers on it. A
    /// grid square is one tile cell: TileSpacing x TileSpacing characters.
    /// </summary>
    private static MapProject BuildProject( int MapWidth, int MapHeight, int TileSpacing, params MapProject.Marker[] Markers )
    {
      var project = new MapProject();
      project.BackgroundColor = 0;
      for ( int t = 0; t < 3; ++t )
      {
        var tile = new MapProject.Tile() { Index = t, Name = "Tile" + t, Passable = true };
        tile.Chars.Resize( TileSpacing, TileSpacing );
        for ( int cy = 0; cy < TileSpacing; ++cy )
        {
          for ( int cx = 0; cx < TileSpacing; ++cx )
          {
            tile.Chars[cx, cy] = new MapProject.TileChar { Character = (byte)t, Color = (byte)( 1 + t ) };
          }
        }
        project.Charsets[0].Tiles.Add( tile );
      }
      project.MarkerTypes.Add( new MapProject.MarkerType() { ID = 0, Name = "Door", TagID = 1 } );

      var map = new MapProject.Map() { Name = "Alpha", TileSpacingX = TileSpacing, TileSpacingY = TileSpacing };
      map.Tiles.Resize( MapWidth, MapHeight );
      map.CharBlockedOverrides.Resize( MapWidth * TileSpacing, MapHeight * TileSpacing );
      map.EnsureDefaultLayers();
      foreach ( var marker in Markers )
      {
        map.Markers.Add( marker );
      }
      project.Maps.Add( map );
      project.CurrentMapIndex = 0;
      return project;
    }



    /// <summary>The usual fixture: a 20 x 12 map of 8 x 8 pixel squares, small enough to be on screen whole.</summary>
    private static MapProject BuildProject( params MapProject.Marker[] Markers )
    {
      return BuildProject( 20, 12, 1, Markers );
    }



    private static MapProject.Marker Marker( int X, int Y, int Width, int Height, int LayerIndex = 0 )
    {
      return new MapProject.Marker() { Type = 0, X = X, Y = Y, Width = Width, Height = Height, LayerIndex = LayerIndex };
    }



    private static void CreateHandles( Control Control )
    {
      var handle = Control.Handle;
      foreach ( Control child in Control.Controls )
      {
        CreateHandles( child );
      }
    }



    private static FieldInfo FieldOf( object Owner, string Name )
    {
      var field = Owner.GetType().GetField( Name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public );
      Assert.IsNotNull( field, "field '" + Name + "' not found" );
      return field;
    }



    private static T Get<T>( object Owner, string Name )
    {
      return (T)FieldOf( Owner, Name ).GetValue( Owner );
    }



    private static object Invoke( object Owner, string Name, params object[] Args )
    {
      var method = Owner.GetType().GetMethod( Name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public );
      Assert.IsNotNull( method, "method '" + Name + "' not found" );
      return method.Invoke( Owner, Args );
    }



    private static void SetProperty( object Control, string Name, object Value )
    {
      var property = Control.GetType().GetProperty( Name );
      Assert.IsNotNull( property, Control.GetType().Name + " has no " + Name );
      property.SetValue( Control, Value );
      Application.DoEvents();
    }



    /// <summary>Sets the editor's private tool mode by enum member name, leaving the selection alone.</summary>
    private static void SetToolMode( MapEditor Editor, string Mode )
    {
      var field = FieldOf( Editor, "m_ToolMode" );
      field.SetValue( Editor, Enum.Parse( field.FieldType, Mode ) );
    }



    private static Control Picture( MapEditor Editor )
    {
      return Get<Control>( Editor, "pictureEditor" );
    }



    private static StudioMapProject.Map CurrentMap( MapEditor Editor )
    {
      return Get<StudioMapProject.Map>( Editor, "m_CurrentMap" );
    }



    private static StudioMapProject.Marker Selected( MapEditor Editor )
    {
      return Get<StudioMapProject.Marker>( Editor, "m_SelectedMarker" );
    }



    private static void Select( MapEditor Editor, StudioMapProject.Marker Marker )
    {
      Invoke( Editor, "SelectMarker", new object[] { Marker } );
    }



    /// <summary>An edge resize is holding the mouse (from its press to its release).</summary>
    private static bool Grabbed( MapEditor Editor )
    {
      return FieldOf( Editor, "m_MarkerEdgeResize" ).GetValue( Editor ) != null;
    }



    private static int Undos( MapEditor Editor )
    {
      return Editor.DocumentInfo.UndoManager.NumUndos;
    }



    // ---- the mouse, raised on the canvas the way Windows raises it

    private static void Raise( Control Target, string OnMethod, EventArgs Args )
    {
      var method = typeof( Control ).GetMethod( OnMethod, BindingFlags.Instance | BindingFlags.NonPublic );
      Assert.IsNotNull( method, "Control." + OnMethod + " not found" );
      method.Invoke( Target, new object[] { Args } );
    }



    private static void MoveTo( MapEditor Editor, int X, int Y, MouseButtons Held = MouseButtons.None )
    {
      Raise( Picture( Editor ), "OnMouseMove", new MouseEventArgs( Held, 0, X, Y, 0 ) );
    }



    private static void MoveTo( MapEditor Editor, Point Position, MouseButtons Held = MouseButtons.None )
    {
      MoveTo( Editor, Position.X, Position.Y, Held );
    }



    private static void PressAt( MapEditor Editor, Point Position )
    {
      Raise( Picture( Editor ), "OnMouseDown", new MouseEventArgs( MouseButtons.Left, 1, Position.X, Position.Y, 0 ) );
    }



    private static void ReleaseAt( MapEditor Editor, Point Position )
    {
      Raise( Picture( Editor ), "OnMouseUp", new MouseEventArgs( MouseButtons.Left, 1, Position.X, Position.Y, 0 ) );
    }



    private static void Leave( MapEditor Editor )
    {
      Raise( Picture( Editor ), "OnMouseLeave", EventArgs.Empty );
    }



    /// <summary>The cursor the canvas shows with the mouse at that client pixel.</summary>
    private static Cursor CursorAt( MapEditor Editor, Point Position )
    {
      MoveTo( Editor, Position );
      return Picture( Editor ).Cursor;
    }



    private static string Name( Cursor Cursor )
    {
      if ( Cursor == Cursors.SizeWE ) return "SizeWE";
      if ( Cursor == Cursors.SizeNS ) return "SizeNS";
      if ( Cursor == Cursors.SizeNWSE ) return "SizeNWSE";
      if ( Cursor == Cursors.SizeNESW ) return "SizeNESW";
      if ( Cursor == Cursors.Default ) return "Default";
      if ( Cursor == Cursors.Cross ) return "Cross";
      return ( Cursor == null ) ? "(null)" : Cursor.ToString();
    }



    private static void AssertCursor( Cursor Expected, MapEditor Editor, Point Position, string Where )
    {
      Assert.AreEqual( Name( Expected ), Name( CursorAt( Editor, Position ) ), Where + " at " + Position );
    }



    /// <summary>
    /// What the map canvas shows where, read off the editor's own
    /// mouse-to-map conversion: the absolute map pixel under every client
    /// column and row. Take a new one after anything that changes the view
    /// (zoom, scroll).
    /// </summary>
    private sealed class CanvasMap
    {
      public readonly int[]   MapPixelX;
      public readonly int[]   MapPixelY;
      public readonly int     CellWidth;
      public readonly int     CellHeight;



      public CanvasMap( MapEditor Editor )
      {
        var map = CurrentMap( Editor );
        CellWidth  = map.TileSpacingX * 8;
        CellHeight = map.TileSpacingY * 8;

        var picture = Picture( Editor );
        var method = Editor.GetType().GetMethod( "TryClientToAbsoluteMapPixel", BindingFlags.Instance | BindingFlags.NonPublic );
        Assert.IsNotNull( method, "TryClientToAbsoluteMapPixel not found" );
        MapPixelX = new int[picture.ClientRectangle.Width];
        MapPixelY = new int[picture.ClientRectangle.Height];
        for ( int x = 0; x < MapPixelX.Length; ++x )
        {
          var args = new object[] { x, 0, 0, 0 };
          Assert.IsTrue( (bool)method.Invoke( Editor, args ), "the canvas converts client pixels" );
          MapPixelX[x] = (int)args[2];
        }
        for ( int y = 0; y < MapPixelY.Length; ++y )
        {
          var args = new object[] { 0, y, 0, 0 };
          Assert.IsTrue( (bool)method.Invoke( Editor, args ), "the canvas converts client pixels" );
          MapPixelY[y] = (int)args[3];
        }
      }



      public int Width
      {
        get { return MapPixelX.Length; }
      }



      public int Height
      {
        get { return MapPixelY.Length; }
      }



      /// <summary>The first client column that shows map pixel MapPixel or one right of it.</summary>
      public int ColumnAt( int MapPixel )
      {
        for ( int x = 0; x < MapPixelX.Length; ++x )
        {
          if ( MapPixelX[x] >= MapPixel )
          {
            return x;
          }
        }
        Assert.Fail( "map pixel column " + MapPixel + " is not on the canvas (it shows " + MapPixelX[0] + ".." + MapPixelX[MapPixelX.Length - 1] + ")" );
        return -1;
      }



      /// <summary>The first client row that shows map pixel MapPixel or one below it.</summary>
      public int RowAt( int MapPixel )
      {
        for ( int y = 0; y < MapPixelY.Length; ++y )
        {
          if ( MapPixelY[y] >= MapPixel )
          {
            return y;
          }
        }
        Assert.Fail( "map pixel row " + MapPixel + " is not on the canvas (it shows " + MapPixelY[0] + ".." + MapPixelY[MapPixelY.Length - 1] + ")" );
        return -1;
      }



      /// <summary>
      /// The client pixels a press on which lands on one of the marker's
      /// squares: left/top inclusive, right/bottom exclusive.
      /// </summary>
      public Rectangle Footprint( StudioMapProject.Marker M )
      {
        return Rectangle.FromLTRB( ColumnAt( M.X * CellWidth ),
                                   RowAt( M.Y * CellHeight ),
                                   ColumnAt( ( M.X + M.Width ) * CellWidth ),
                                   RowAt( ( M.Y + M.Height ) * CellHeight ) );
      }



      /// <summary>The client position MapPixelsX / MapPixelsY map pixels away from From.</summary>
      public Point Travelled( Point From, int MapPixelsX, int MapPixelsY )
      {
        int toX = ( MapPixelsX == 0 ) ? From.X : ColumnAt( MapPixelX[From.X] + MapPixelsX );
        int toY = ( MapPixelsY == 0 ) ? From.Y : RowAt( MapPixelY[From.Y] + MapPixelsY );
        return new Point( toX, toY );
      }
    }



    // ---- where to take hold of a marker. Two pixels in from a side is in the
    // ---- middle of the half of the grip that lies inside the footprint.

    private static Point RightGrip( Rectangle F )
    {
      return new Point( F.Right - 2, F.Top + F.Height / 2 );
    }

    private static Point LeftGrip( Rectangle F )
    {
      return new Point( F.Left + 1, F.Top + F.Height / 2 );
    }

    private static Point TopGrip( Rectangle F )
    {
      return new Point( F.Left + F.Width / 2, F.Top + 1 );
    }

    private static Point BottomGrip( Rectangle F )
    {
      return new Point( F.Left + F.Width / 2, F.Bottom - 2 );
    }

    private static Point Middle( Rectangle F )
    {
      return new Point( F.Left + F.Width / 2, F.Top + F.Height / 2 );
    }



    /// <summary>
    /// A whole drag: the mouse comes to rest on Press, the left button goes
    /// down, the mouse visits each of Via with the button held and the button
    /// is released on the last of them.
    /// </summary>
    private static void Drag( MapEditor Editor, Point Press, params Point[] Via )
    {
      MoveTo( Editor, Press );
      PressAt( Editor, Press );
      foreach ( var position in Via )
      {
        MoveTo( Editor, position, MouseButtons.Left );
      }
      ReleaseAt( Editor, ( Via.Length > 0 ) ? Via[Via.Length - 1] : Press );
    }



    private static string Describe( StudioMapProject.Marker M )
    {
      return "(" + M.X + "," + M.Y + ") " + M.Width + "x" + M.Height;
    }



    private static void AssertFootprint( int X, int Y, int Width, int Height, StudioMapProject.Marker M, string Why )
    {
      Assert.AreEqual( "(" + X + "," + Y + ") " + Width + "x" + Height, Describe( M ), Why );
    }



    /// <summary>Opens a project in a real editor (handles created, never shown), marker tool on, and runs Body.</summary>
    private static void WithEditor( MapProject Project, Action<MapEditor, StudioMapProject.Map> Body )
    {
      StudioTestHost.RunOnSta( () =>
      {
        string path = Path.Combine( Path.GetTempPath(), "C64StudioMarkerEdge_" + Guid.NewGuid().ToString( "N" ) + ".mapproject" );
        File.WriteAllBytes( path, Project.SaveToBuffer().Data() );
        try
        {
          using ( var editor = new MapEditor( StudioTestHost.CreateCore() ) )
          {
            editor.DocumentInfo.DocumentFilename = path;
            Assert.IsTrue( editor.LoadDocument(), "the project loads" );
            CreateHandles( editor );
            Application.DoEvents();

            var map = CurrentMap( editor );
            Assert.IsNotNull( map, "the editor has a current map" );
            SetProperty( Get<Control>( editor, "btnToolMarker" ), "Checked", true );
            Assert.AreEqual( "MARKER", FieldOf( editor, "m_ToolMode" ).GetValue( editor ).ToString(), "the marker tool is active" );
            Assert.IsFalse( editor.Modified, "a freshly opened project is not modified" );
            Body( editor, map );
          }
        }
        finally
        {
          foreach ( var file in new[] { path,
                                        Path.ChangeExtension( path, ".mapscratch" ),
                                        Path.ChangeExtension( path, ".mapoutlines" ) } )
          {
            try
            {
              if ( File.Exists( file ) )
              {
                File.Delete( file );
              }
            }
            catch ( IOException )
            {
            }
          }
        }
      } );
    }



    // ================================================================
    // 1. The cursor over a side
    // ================================================================

    [TestMethod]
    public void TestHoveringASideOrCornerShowsItsResizeCursorAndTouchesNothing()
    {
      WithEditor( BuildProject( Marker( 6, 4, 4, 3 ) ), ( editor, map ) =>
      {
        var m = map.Markers[0];
        var canvas = new CanvasMap( editor );
        var f = canvas.Footprint( m );
        int undos = Undos( editor );

        // nothing selected: a marker has no grip
        AssertCursor( Cursors.Default, editor, RightGrip( f ), "no marker selected" );

        Select( editor, m );
        AssertCursor( Cursors.SizeWE, editor, RightGrip( f ), "right side" );
        AssertCursor( Cursors.SizeWE, editor, LeftGrip( f ), "left side" );
        AssertCursor( Cursors.SizeNS, editor, TopGrip( f ), "top side" );
        AssertCursor( Cursors.SizeNS, editor, BottomGrip( f ), "bottom side" );

        // the grip reaches outside the footprint as well
        AssertCursor( Cursors.SizeWE, editor, new Point( f.Right + 2, Middle( f ).Y ), "just right of the right side" );
        AssertCursor( Cursors.SizeWE, editor, new Point( f.Left - 3, Middle( f ).Y ), "just left of the left side" );
        AssertCursor( Cursors.SizeNS, editor, new Point( Middle( f ).X, f.Top - 3 ), "just above the top side" );
        AssertCursor( Cursors.SizeNS, editor, new Point( Middle( f ).X, f.Bottom + 2 ), "just below the bottom side" );

        // the corners, from inside and from outside
        AssertCursor( Cursors.SizeNWSE, editor, new Point( f.Left + 1, f.Top + 1 ), "top-left corner" );
        AssertCursor( Cursors.SizeNWSE, editor, new Point( f.Right - 2, f.Bottom - 2 ), "bottom-right corner" );
        AssertCursor( Cursors.SizeNESW, editor, new Point( f.Right - 2, f.Top + 1 ), "top-right corner" );
        AssertCursor( Cursors.SizeNESW, editor, new Point( f.Left + 1, f.Bottom - 2 ), "bottom-left corner" );
        AssertCursor( Cursors.SizeNWSE, editor, new Point( f.Left - 3, f.Top - 3 ), "outside the top-left corner" );
        AssertCursor( Cursors.SizeNWSE, editor, new Point( f.Right + 2, f.Bottom + 2 ), "outside the bottom-right corner" );

        // the middle of the marker moves it, the rest of the map is not a grip
        AssertCursor( Cursors.Default, editor, Middle( f ), "the middle of the marker" );
        AssertCursor( Cursors.Default, editor, new Point( f.Right + 12, Middle( f ).Y ), "well right of the marker" );
        AssertCursor( Cursors.Default, editor, new Point( Middle( f ).X, f.Top - 12 ), "well above the marker" );
        AssertCursor( Cursors.Default, editor, new Point( f.Right + 12, f.Bottom + 12 ), "well past the corner" );

        // leaving the canvas takes the resize cursor away
        AssertCursor( Cursors.SizeWE, editor, RightGrip( f ), "right side" );
        Leave( editor );
        Assert.AreEqual( "Default", Name( Picture( editor ).Cursor ), "the mouse left the canvas" );

        // something that changes under a resting mouse: the next repaint
        // looks again (RefreshMarkerEdgeCursor is what it calls)
        AssertCursor( Cursors.SizeWE, editor, RightGrip( f ), "right side" );
        Select( editor, null );
        Invoke( editor, "RefreshMarkerEdgeCursor" );
        Assert.AreEqual( "Default", Name( Picture( editor ).Cursor ), "deselected under a resting mouse" );
        Select( editor, m );
        Invoke( editor, "RefreshMarkerEdgeCursor" );
        Assert.AreEqual( "SizeWE", Name( Picture( editor ).Cursor ), "selected again under a resting mouse" );

        // a button that is already down belongs to another gesture (a marker
        // being moved passes under the mouse grip first): no promise of a grab
        MoveTo( editor, RightGrip( f ), MouseButtons.Left );
        Assert.AreEqual( "Default", Name( Picture( editor ).Cursor ), "the left button is held for something else" );
        MoveTo( editor, RightGrip( f ), MouseButtons.Right );
        Assert.AreEqual( "Default", Name( Picture( editor ).Cursor ), "the right button is held" );
        MoveTo( editor, RightGrip( f ) );
        Assert.AreEqual( "SizeWE", Name( Picture( editor ).Cursor ), "no button held any more" );

        // a cursor that belongs to something else (the cross of an armed
        // paste) is never taken away
        MoveTo( editor, Middle( f ) );
        Picture( editor ).Cursor = Cursors.Cross;
        MoveTo( editor, new Point( f.Right + 12, Middle( f ).Y ) );
        Assert.AreEqual( "Cross", Name( Picture( editor ).Cursor ), "not our cursor to reset" );
        Picture( editor ).Cursor = Cursors.Default;

        AssertFootprint( 6, 4, 4, 3, m, "hovering resizes nothing" );
        Assert.IsFalse( editor.Modified, "hovering is looking around" );
        Assert.AreEqual( undos, Undos( editor ), "and adds no undo step" );
        Assert.IsFalse( Grabbed( editor ), "nothing was grabbed" );
      } );
    }



    // ================================================================
    // 2. The grip is measured in screen pixels - mind the zoom
    // ================================================================

    /// <summary>The run of client pixels along a line on which the marker reports exactly this side.</summary>
    private static List<int> Band( MapEditor Editor, StudioMapProject.Marker M, string Side, int From, int To, Func<int, Point> PointAt )
    {
      var band = new List<int>();
      for ( int i = From; i <= To; ++i )
      {
        var point = PointAt( i );
        if ( Invoke( Editor, "MarkerEdgesAt", M, point.X, point.Y ).ToString() == Side )
        {
          band.Add( i );
        }
      }
      return band;
    }



    private static void AssertBand( List<int> Band, int Edge, string Where )
    {
      string found = "[" + string.Join( ",", Band ) + "] around the side at " + Edge;
      Assert.AreEqual( 8, Band.Count, Where + ": the grip is 8 screen pixels wide - " + found );
      Assert.AreEqual( Band[0] + 7, Band[7], Where + ": in one piece - " + found );
      // 4 outside the footprint and 4 inside. The side itself is read off the
      // mouse conversion (float) and the grip off the drawing one (double):
      // they may disagree by one pixel where a square boundary falls exactly
      // on a client pixel.
      Assert.IsTrue( Math.Abs( Band[0] - ( Edge - 4 ) ) <= 1, Where + ": centred on the side - " + found );
    }



    [TestMethod]
    public void TestTheGripIsEightScreenPixelsWideAtEveryZoomLevel()
    {
      WithEditor( BuildProject( Marker( 6, 4, 4, 3 ) ), ( editor, map ) =>
      {
        var m = map.Markers[0];
        Select( editor, m );

        var squareWidths = new List<double>();
        int expectedWidth = 4;
        foreach ( int zoom in new[] { 50, 100, 200 } )
        {
          Invoke( editor, "SetMapZoomPercent", zoom );
          Application.DoEvents();
          Assert.AreEqual( zoom, Get<int>( editor, "m_MapZoomPercent" ), "the zoom level was taken" );

          var canvas = new CanvasMap( editor );
          var f = canvas.Footprint( m );
          string where = zoom + "%";
          squareWidths.Add( f.Width / (double)m.Width );

          Assert.IsTrue( ( f.Left >= 12 ) && ( f.Top >= 12 ) && ( f.Right <= canvas.Width - 12 ) && ( f.Bottom <= canvas.Height - 12 ),
                         where + ": the marker is on screen with room around it - " + f + " on " + canvas.Width + "x" + canvas.Height );

          int midX = Middle( f ).X;
          int midY = Middle( f ).Y;
          AssertBand( Band( editor, m, "Left",   f.Left - 12,   f.Left + 12,   x => new Point( x, midY ) ), f.Left,   where + " left" );
          AssertBand( Band( editor, m, "Right",  f.Right - 12,  f.Right + 12,  x => new Point( x, midY ) ), f.Right,  where + " right" );
          AssertBand( Band( editor, m, "Top",    f.Top - 12,    f.Top + 12,    y => new Point( midX, y ) ), f.Top,    where + " top" );
          AssertBand( Band( editor, m, "Bottom", f.Bottom - 12, f.Bottom + 12, y => new Point( midX, y ) ), f.Bottom, where + " bottom" );

          // and a drag by one grid square (8 map pixels - a different number
          // of screen pixels at every zoom level) is one square at each
          var press = RightGrip( f );
          Drag( editor, press, canvas.Travelled( press, 8, 0 ) );
          ++expectedWidth;
          AssertFootprint( 6, 4, expectedWidth, 3, m, where + ": one square wider" );
        }

        Assert.IsTrue( ( squareWidths[1] >= squareWidths[0] * 1.5 ) && ( squareWidths[2] >= squareWidths[1] * 1.5 ),
                       "the three zoom levels really show a grid square at different sizes: "
                       + string.Join( " / ", squareWidths.Select( w => w.ToString( "0.0" ) ) ) + " screen pixels" );
      } );
    }



    [TestMethod]
    public void TestATinyMarkerKeepsAMiddleToMoveItBy()
    {
      WithEditor( BuildProject( Marker( 6, 4, 1, 1 ) ), ( editor, map ) =>
      {
        var m = map.Markers[0];
        Select( editor, m );
        Invoke( editor, "SetMapZoomPercent", 50 );
        Application.DoEvents();

        var canvas = new CanvasMap( editor );
        var f = canvas.Footprint( m );
        Assert.IsTrue( f.Width <= 10, "a single square at the smallest zoom is only a few screen pixels: " + f );

        AssertCursor( Cursors.Default, editor, Middle( f ), "the middle is still for moving" );
        AssertCursor( Cursors.SizeWE, editor, new Point( f.Left, Middle( f ).Y ), "left side" );
        AssertCursor( Cursors.SizeWE, editor, new Point( f.Right - 1, Middle( f ).Y ), "right side" );
        AssertCursor( Cursors.SizeNS, editor, new Point( Middle( f ).X, f.Top ), "top side" );
        AssertCursor( Cursors.SizeNS, editor, new Point( Middle( f ).X, f.Bottom - 1 ), "bottom side" );
      } );
    }



    // ================================================================
    // 3. Dragging: whole grid squares
    // ================================================================

    [TestMethod]
    public void TestTheRightSideFollowsTheMouseInWholeGridSquares()
    {
      WithEditor( BuildProject( Marker( 6, 4, 4, 3 ) ), ( editor, map ) =>
      {
        var m = map.Markers[0];
        Select( editor, m );
        var canvas = new CanvasMap( editor );
        var press = RightGrip( canvas.Footprint( m ) );
        int undos = Undos( editor );

        MoveTo( editor, press );
        PressAt( editor, press );
        Assert.IsTrue( Grabbed( editor ), "the right side is grabbed" );
        AssertFootprint( 6, 4, 4, 3, m, "the press alone changes nothing" );
        Assert.AreEqual( undos, Undos( editor ), "the press alone is no undo step" );
        Assert.IsFalse( editor.Modified, "the press alone is no edit" );

        // a grid square is 8 map pixels: under half of one is not a step yet
        MoveTo( editor, canvas.Travelled( press, 2, 0 ), MouseButtons.Left );
        AssertFootprint( 6, 4, 4, 3, m, "2 pixels: not a square yet" );
        Assert.AreEqual( undos, Undos( editor ), "no change, no undo step" );
        Assert.IsFalse( editor.Modified, "no change, no edit" );

        MoveTo( editor, canvas.Travelled( press, 6, 0 ), MouseButtons.Left );
        AssertFootprint( 6, 4, 5, 3, m, "6 pixels: the nearest square boundary is one square on" );
        Assert.IsTrue( editor.Modified, "resizing is an edit" );

        MoveTo( editor, canvas.Travelled( press, 9, 0 ), MouseButtons.Left );
        AssertFootprint( 6, 4, 5, 3, m, "9 pixels: still one square" );

        MoveTo( editor, canvas.Travelled( press, 22, 0 ), MouseButtons.Left );
        AssertFootprint( 6, 4, 7, 3, m, "22 pixels: three squares" );

        // the mouse wandering up or down does not matter to a side
        MoveTo( editor, canvas.Travelled( press, 22, 30 ), MouseButtons.Left );
        AssertFootprint( 6, 4, 7, 3, m, "a side only moves along its own axis" );

        MoveTo( editor, canvas.Travelled( press, -6, 0 ), MouseButtons.Left );
        AssertFootprint( 6, 4, 3, 3, m, "back past the start: one square narrower" );

        MoveTo( editor, canvas.Travelled( press, -2, 0 ), MouseButtons.Left );
        AssertFootprint( 6, 4, 4, 3, m, "and back at the start it is the size it was" );

        MoveTo( editor, canvas.Travelled( press, 14, 0 ), MouseButtons.Left );
        ReleaseAt( editor, canvas.Travelled( press, 14, 0 ) );
        AssertFootprint( 6, 4, 6, 3, m, "released two squares wider" );
        Assert.IsFalse( Grabbed( editor ), "the release lets go" );
        Assert.AreEqual( undos + 1, Undos( editor ), "the whole drag is one undo step" );
        Assert.AreSame( m, Selected( editor ), "the marker stays selected" );

        // the button is up: moving the mouse resizes nothing any more
        MoveTo( editor, canvas.Travelled( press, 40, 0 ) );
        AssertFootprint( 6, 4, 6, 3, m, "the drag is over" );
      } );
    }



    [TestMethod]
    public void TestTheLeftAndTopSidesMoveTheAnchorAndTheOppositeSideStays()
    {
      WithEditor( BuildProject( Marker( 6, 4, 4, 3 ) ), ( editor, map ) =>
      {
        var m = map.Markers[0];
        Select( editor, m );
        var canvas = new CanvasMap( editor );

        var left = LeftGrip( canvas.Footprint( m ) );
        Drag( editor, left, canvas.Travelled( left, -16, 0 ) );
        AssertFootprint( 4, 4, 6, 3, m, "left side two squares to the left: the right side stays at 10" );

        left = LeftGrip( canvas.Footprint( m ) );
        Drag( editor, left, canvas.Travelled( left, 24, 0 ) );
        AssertFootprint( 7, 4, 3, 3, m, "left side three squares to the right" );

        var top = TopGrip( canvas.Footprint( m ) );
        Drag( editor, top, canvas.Travelled( top, 0, -8 ) );
        AssertFootprint( 7, 3, 3, 4, m, "top side one square up: the bottom side stays at 7" );

        top = TopGrip( canvas.Footprint( m ) );
        Drag( editor, top, canvas.Travelled( top, 0, 16 ) );
        AssertFootprint( 7, 5, 3, 2, m, "top side two squares down" );

        var bottom = BottomGrip( canvas.Footprint( m ) );
        Drag( editor, bottom, canvas.Travelled( bottom, 0, 24 ) );
        AssertFootprint( 7, 5, 3, 5, m, "bottom side three squares down" );
      } );
    }



    [TestMethod]
    public void TestACornerResizesBothWaysAtOnce()
    {
      WithEditor( BuildProject( Marker( 6, 4, 4, 3 ) ), ( editor, map ) =>
      {
        var m = map.Markers[0];
        Select( editor, m );
        var canvas = new CanvasMap( editor );
        int undos = Undos( editor );

        var f = canvas.Footprint( m );
        var bottomRight = new Point( f.Right - 2, f.Bottom - 2 );
        Drag( editor, bottomRight, canvas.Travelled( bottomRight, 16, 8 ) );
        AssertFootprint( 6, 4, 6, 4, m, "bottom-right corner: two wider, one taller" );

        f = canvas.Footprint( m );
        var topLeft = new Point( f.Left + 1, f.Top + 1 );
        Drag( editor, topLeft, canvas.Travelled( topLeft, 8, -16 ) );
        AssertFootprint( 7, 2, 5, 6, m, "top-left corner: one narrower from the left, two taller upwards" );

        f = canvas.Footprint( m );
        var outsideTopRight = new Point( f.Right + 2, f.Top - 3 );
        Drag( editor, outsideTopRight, canvas.Travelled( outsideTopRight, -8, 8 ) );
        AssertFootprint( 7, 3, 4, 5, m, "top-right corner, taken from just outside it" );

        Assert.AreEqual( undos + 3, Undos( editor ), "three drags, three undo steps" );
      } );
    }



    [TestMethod]
    public void TestAGridSquareIsATileCell()
    {
      // 2x2 characters per tile: a grid square is 16 x 16 map pixels.
      WithEditor( BuildProject( 10, 6, 2, Marker( 3, 2, 2, 1 ) ), ( editor, map ) =>
      {
        var m = map.Markers[0];
        Select( editor, m );
        var canvas = new CanvasMap( editor );
        Assert.AreEqual( 16, canvas.CellWidth );
        var press = RightGrip( canvas.Footprint( m ) );

        MoveTo( editor, press );
        PressAt( editor, press );
        MoveTo( editor, canvas.Travelled( press, 5, 0 ), MouseButtons.Left );
        AssertFootprint( 3, 2, 2, 1, m, "5 pixels of a 16 pixel square: not a step" );
        MoveTo( editor, canvas.Travelled( press, 11, 0 ), MouseButtons.Left );
        AssertFootprint( 3, 2, 3, 1, m, "11 pixels: one square" );
        MoveTo( editor, canvas.Travelled( press, 27, 0 ), MouseButtons.Left );
        AssertFootprint( 3, 2, 4, 1, m, "27 pixels: two squares" );
        ReleaseAt( editor, canvas.Travelled( press, 27, 0 ) );

        var bottom = BottomGrip( canvas.Footprint( m ) );
        Drag( editor, bottom, canvas.Travelled( bottom, 0, 32 ) );
        AssertFootprint( 3, 2, 4, 3, m, "32 pixels down: two squares taller" );
      } );
    }



    // ================================================================
    // 4. Where a side stops
    // ================================================================

    [TestMethod]
    public void TestASideStopsAtOneSquareTheMapBorderAndTheNextMarker()
    {
      // the neighbour shares the layer; the one on another layer is not in the way
      WithEditor( BuildProject( Marker( 6, 4, 4, 3 ), Marker( 13, 4, 2, 3 ), Marker( 6, 8, 4, 1, 1 ) ), ( editor, map ) =>
      {
        var m = map.Markers[0];
        Select( editor, m );
        var canvas = new CanvasMap( editor );
        var farRight = new Func<Point, Point>( p => new Point( canvas.Width + 500, p.Y ) );
        var farLeft  = new Func<Point, Point>( p => new Point( -500, p.Y ) );
        var farDown  = new Func<Point, Point>( p => new Point( p.X, canvas.Height + 500 ) );
        var farUp    = new Func<Point, Point>( p => new Point( p.X, -500 ) );

        var grip = RightGrip( canvas.Footprint( m ) );
        Drag( editor, grip, farRight( grip ) );
        AssertFootprint( 6, 4, 7, 3, m, "right side: up against the marker at column 13" );

        grip = BottomGrip( canvas.Footprint( m ) );
        Drag( editor, grip, farDown( grip ) );
        AssertFootprint( 6, 4, 7, 8, m, "bottom side: the map's last row, straight over the marker on the other layer" );

        grip = LeftGrip( canvas.Footprint( m ) );
        Drag( editor, grip, farLeft( grip ) );
        AssertFootprint( 0, 4, 13, 8, m, "left side: the map's first column" );

        grip = TopGrip( canvas.Footprint( m ) );
        Drag( editor, grip, farUp( grip ) );
        AssertFootprint( 0, 0, 13, 12, m, "top side: the map's first row" );

        // and the other way a marker never gets smaller than one square
        grip = RightGrip( canvas.Footprint( m ) );
        Drag( editor, grip, farLeft( grip ) );
        AssertFootprint( 0, 0, 1, 12, m, "right side dragged past the left one: one square wide" );

        grip = BottomGrip( canvas.Footprint( m ) );
        Drag( editor, grip, farUp( grip ) );
        AssertFootprint( 0, 0, 1, 1, m, "bottom side dragged past the top one: one square tall" );

        grip = RightGrip( canvas.Footprint( m ) );
        Drag( editor, grip, canvas.Travelled( grip, 40, 0 ) );
        AssertFootprint( 0, 0, 6, 1, m, "five squares wider" );

        grip = LeftGrip( canvas.Footprint( m ) );
        Drag( editor, grip, farRight( grip ) );
        AssertFootprint( 5, 0, 1, 1, m, "left side dragged past the right one: the last square before it" );

        // a marker taller than the gap cannot squeeze past the neighbour either
        grip = BottomGrip( canvas.Footprint( m ) );
        Drag( editor, grip, canvas.Travelled( grip, 0, 48 ) );
        AssertFootprint( 5, 0, 1, 7, m, "six squares taller, next to nothing" );
        grip = RightGrip( canvas.Footprint( m ) );
        Drag( editor, grip, farRight( grip ) );
        AssertFootprint( 5, 0, 8, 7, m, "right side: stops at the neighbour it now shares rows with" );
      } );
    }



    [TestMethod]
    public void TestOnACornerTheSideMovingInwardMakesRoomForTheOtherOne()
    {
      // N sits right of the marker's bottom row (rows 4..6, N in row 6).
      WithEditor( BuildProject( Marker( 6, 4, 4, 3 ), Marker( 10, 6, 1, 1 ) ), ( editor, map ) =>
      {
        var m = map.Markers[0];
        Select( editor, m );
        var canvas = new CanvasMap( editor );

        var f = canvas.Footprint( m );
        var corner = new Point( f.Right - 2, f.Bottom - 2 );
        Drag( editor, corner, canvas.Travelled( corner, 16, -8 ) );
        AssertFootprint( 6, 4, 6, 2, m, "one row shorter clears the neighbour, so two columns wider fits" );

        f = canvas.Footprint( m );
        var bottom = BottomGrip( f );
        Drag( editor, bottom, canvas.Travelled( bottom, 0, 8 ) );
        AssertFootprint( 6, 4, 6, 2, m, "and now the neighbour is below it, in the way" );
      } );

      // D sits diagonally off the bottom-right corner: only one of the two
      // sides can go there, and it is the horizontal one.
      WithEditor( BuildProject( Marker( 6, 4, 2, 2 ), Marker( 8, 6, 1, 1 ) ), ( editor, map ) =>
      {
        var m = map.Markers[0];
        Select( editor, m );
        var canvas = new CanvasMap( editor );

        var f = canvas.Footprint( m );
        var corner = new Point( f.Right - 2, f.Bottom - 2 );
        Drag( editor, corner, canvas.Travelled( corner, 8, 8 ) );
        AssertFootprint( 6, 4, 3, 2, m, "wider first; taller would then cover the marker at the corner" );
        AssertFootprint( 8, 6, 1, 1, map.Markers[1], "which stays where it is" );
      } );
    }



    [TestMethod]
    public void TestAMarkerHangingOffTheMapCanOnlyShrink()
    {
      // columns 18..21 of a 20 column map: like the Width + button, a side
      // only moves outward while the whole footprint is on the map.
      WithEditor( BuildProject( Marker( 18, 4, 4, 3 ) ), ( editor, map ) =>
      {
        var m = map.Markers[0];
        Select( editor, m );
        var canvas = new CanvasMap( editor );
        int undos = Undos( editor );

        var grip = RightGrip( canvas.Footprint( m ) );
        Drag( editor, grip, canvas.Travelled( grip, 16, 0 ) );
        AssertFootprint( 18, 4, 4, 3, m, "right side outward: refused" );
        grip = LeftGrip( canvas.Footprint( m ) );
        Drag( editor, grip, canvas.Travelled( grip, -16, 0 ) );
        AssertFootprint( 18, 4, 4, 3, m, "left side outward: refused" );
        grip = BottomGrip( canvas.Footprint( m ) );
        Drag( editor, grip, canvas.Travelled( grip, 0, 16 ) );
        AssertFootprint( 18, 4, 4, 3, m, "bottom side outward: refused" );
        Assert.AreEqual( undos, Undos( editor ), "a refused drag is no undo step" );
        Assert.IsFalse( editor.Modified, "and no edit" );

        grip = RightGrip( canvas.Footprint( m ) );
        Drag( editor, grip, canvas.Travelled( grip, -8, 0 ) );
        AssertFootprint( 18, 4, 3, 3, m, "right side inward: one narrower" );
        grip = LeftGrip( canvas.Footprint( m ) );
        Drag( editor, grip, canvas.Travelled( grip, 8, 0 ) );
        AssertFootprint( 19, 4, 2, 3, m, "left side inward: one narrower" );
        Assert.AreEqual( undos + 2, Undos( editor ) );
      } );
    }



    [TestMethod]
    public void TestTheSideOfAMarkerInTheFirstColumnCanBeTakenFromOutsideTheMap()
    {
      // The outer half of that grip is left of / above the map's origin,
      // where a press never reaches the tools.
      WithEditor( BuildProject( Marker( 0, 0, 3, 2 ) ), ( editor, map ) =>
      {
        var m = map.Markers[0];
        Select( editor, m );
        var canvas = new CanvasMap( editor );
        var f = canvas.Footprint( m );
        Assert.IsTrue( ( f.Left >= 12 ) && ( f.Top >= 12 ), "the small map sits centred, with room left of and above it: " + f );

        var outsideLeft = new Point( f.Left - 3, Middle( f ).Y );
        AssertCursor( Cursors.SizeWE, editor, outsideLeft, "left of the map's first column" );
        Drag( editor, outsideLeft, canvas.Travelled( outsideLeft, 8, 0 ) );
        AssertFootprint( 1, 0, 2, 2, m, "taken from outside the map: one square narrower from the left" );

        f = canvas.Footprint( m );
        var outsideTop = new Point( Middle( f ).X, f.Top - 3 );
        AssertCursor( Cursors.SizeNS, editor, outsideTop, "above the map's first row" );
        Drag( editor, outsideTop, new Point( outsideTop.X, -500 ) );
        AssertFootprint( 1, 0, 2, 2, m, "the top side is on the map's first row already" );
        Drag( editor, outsideTop, canvas.Travelled( outsideTop, 0, 8 ) );
        AssertFootprint( 1, 1, 2, 1, m, "one square shorter from the top" );
      } );
    }



    [TestMethod]
    public void TestTheGripFollowsAScrolledView()
    {
      WithEditor( BuildProject( Marker( 6, 4, 4, 3 ) ), ( editor, map ) =>
      {
        var m = map.Markers[0];
        Select( editor, m );
        var before = new CanvasMap( editor ).Footprint( m );

        FieldOf( editor, "m_CurEditorOffsetX" ).SetValue( editor, 3 );
        FieldOf( editor, "m_CurEditorOffsetY" ).SetValue( editor, 2 );
        var canvas = new CanvasMap( editor );
        var f = canvas.Footprint( m );
        Assert.IsTrue( ( f.Left < before.Left ) && ( f.Top < before.Top ), "the view scrolled: " + before + " -> " + f );

        AssertCursor( Cursors.Default, editor, RightGrip( before ), "where the side was before scrolling" );
        AssertCursor( Cursors.SizeWE, editor, RightGrip( f ), "where it is now" );
        AssertCursor( Cursors.SizeNS, editor, BottomGrip( f ), "bottom side" );

        var press = RightGrip( f );
        Drag( editor, press, canvas.Travelled( press, 16, 0 ) );
        AssertFootprint( 6, 4, 6, 3, m, "two squares wider, scrolled or not" );
        var top = TopGrip( canvas.Footprint( m ) );
        Drag( editor, top, canvas.Travelled( top, 0, -8 ) );
        AssertFootprint( 6, 3, 6, 4, m, "one square taller upwards" );
      } );
    }



    // ================================================================
    // 5. Undo
    // ================================================================

    [TestMethod]
    public void TestAWholeDragIsOneUndoStep()
    {
      WithEditor( BuildProject( Marker( 6, 4, 4, 3 ), Marker( 1, 1, 1, 1 ) ), ( editor, map ) =>
      {
        var m = map.Markers[0];
        Select( editor, m );
        var canvas = new CanvasMap( editor );
        int undos = Undos( editor );

        // one drag that changes the size five times on the way
        var f = canvas.Footprint( m );
        var corner = new Point( f.Right - 2, f.Bottom - 2 );
        Drag( editor, corner,
              canvas.Travelled( corner, 8, 0 ),
              canvas.Travelled( corner, 16, 8 ),
              canvas.Travelled( corner, 24, 16 ),
              canvas.Travelled( corner, 16, 24 ),
              canvas.Travelled( corner, 16, 16 ) );
        AssertFootprint( 6, 4, 6, 5, m, "the drag" );
        Assert.AreEqual( undos + 1, Undos( editor ), "five changes, ONE undo step" );

        // a second drag is a second step
        var left = LeftGrip( canvas.Footprint( m ) );
        Drag( editor, left, canvas.Travelled( left, -8, 0 ), canvas.Travelled( left, -16, 0 ) );
        AssertFootprint( 4, 4, 8, 5, m, "the second drag" );
        Assert.AreEqual( undos + 2, Undos( editor ) );

        // undo puts fresh marker objects on the map - read them again
        editor.DocumentInfo.UndoManager.Undo();
        var after = CurrentMap( editor );
        Assert.AreEqual( 2, after.Markers.Count );
        AssertFootprint( 6, 4, 6, 5, after.Markers[0], "one undo: the second drag is gone, all of it" );
        AssertFootprint( 1, 1, 1, 1, after.Markers[1], "the other marker was never touched" );

        editor.DocumentInfo.UndoManager.Undo();
        after = CurrentMap( editor );
        AssertFootprint( 6, 4, 4, 3, after.Markers[0], "a second undo: back to how it was grabbed" );
        Assert.AreEqual( undos, Undos( editor ) );

        editor.DocumentInfo.UndoManager.Redo();
        after = CurrentMap( editor );
        AssertFootprint( 6, 4, 6, 5, after.Markers[0], "redo: the first drag again" );
        editor.DocumentInfo.UndoManager.Redo();
        after = CurrentMap( editor );
        AssertFootprint( 4, 4, 8, 5, after.Markers[0], "redo: and the second" );

        // the marker that was selected is no longer on the map (undo replaced
        // it), so there is nothing to take hold of until one is selected again
        var live = after.Markers[0];
        var liveFootprint = canvas.Footprint( live );
        AssertCursor( Cursors.Default, editor, RightGrip( liveFootprint ), "the selection did not survive the undo" );
        PressAt( editor, RightGrip( liveFootprint ) );
        Assert.IsFalse( Grabbed( editor ), "so nothing is grabbed" );
        ReleaseAt( editor, RightGrip( liveFootprint ) );

        Select( editor, live );
        AssertCursor( Cursors.SizeWE, editor, RightGrip( liveFootprint ), "selected again" );
        int undosNow = Undos( editor );
        Drag( editor, RightGrip( liveFootprint ), canvas.Travelled( RightGrip( liveFootprint ), -8, 0 ) );
        AssertFootprint( 4, 4, 7, 5, live, "and resizable again" );
        Assert.AreEqual( undosNow + 1, Undos( editor ) );
      } );
    }



    [TestMethod]
    public void TestAnUndoOrADeselectInTheMiddleOfADragEndsIt()
    {
      WithEditor( BuildProject( Marker( 6, 4, 4, 3 ) ), ( editor, map ) =>
      {
        var m = map.Markers[0];
        Select( editor, m );
        var canvas = new CanvasMap( editor );
        int undos = Undos( editor );
        var press = RightGrip( canvas.Footprint( m ) );

        // Ctrl+Z with the button still held
        MoveTo( editor, press );
        PressAt( editor, press );
        MoveTo( editor, canvas.Travelled( press, 8, 0 ), MouseButtons.Left );
        AssertFootprint( 6, 4, 5, 3, m, "one square wider" );
        Assert.AreEqual( undos + 1, Undos( editor ) );

        editor.DocumentInfo.UndoManager.Undo();
        var live = CurrentMap( editor ).Markers[0];
        Assert.AreNotSame( m, live, "undo replaced the marker object" );
        AssertFootprint( 6, 4, 4, 3, live, "undone" );

        MoveTo( editor, canvas.Travelled( press, 24, 0 ), MouseButtons.Left );
        AssertFootprint( 6, 4, 4, 3, live, "the marker on the map is left alone" );
        AssertFootprint( 6, 4, 5, 3, m, "and so is the one that is gone" );
        Assert.AreEqual( undos, Undos( editor ), "no new undo step" );
        Assert.AreEqual( "Default", Name( Picture( editor ).Cursor ), "the resize cursor is gone" );
        Assert.IsTrue( Grabbed( editor ), "the rest of the hold is swallowed, it does not fall through to the tool" );

        ReleaseAt( editor, canvas.Travelled( press, 24, 0 ) );
        Assert.IsFalse( Grabbed( editor ) );
        AssertFootprint( 6, 4, 4, 3, live, "the release does nothing either" );

        // Escape (deselect) with the button still held
        Select( editor, live );
        press = RightGrip( canvas.Footprint( live ) );
        undos = Undos( editor );
        MoveTo( editor, press );
        PressAt( editor, press );
        MoveTo( editor, canvas.Travelled( press, 8, 0 ), MouseButtons.Left );
        AssertFootprint( 6, 4, 5, 3, live, "one square wider" );
        Select( editor, null );
        MoveTo( editor, canvas.Travelled( press, 24, 0 ), MouseButtons.Left );
        AssertFootprint( 6, 4, 5, 3, live, "deselected: the side stops following the mouse" );
        ReleaseAt( editor, canvas.Travelled( press, 24, 0 ) );
        Assert.IsFalse( Grabbed( editor ) );
        Assert.AreEqual( undos + 1, Undos( editor ), "what was resized before stays one undo step" );
        Assert.IsNull( Selected( editor ), "and the release does not select anything" );

        // Escape with the button held on a grip, before the mouse moved at
        // all: the release on the spot is not a click that selects it again
        Select( editor, live );
        press = RightGrip( canvas.Footprint( live ) );
        MoveTo( editor, press );
        PressAt( editor, press );
        Assert.IsTrue( Grabbed( editor ) );
        Select( editor, null );
        ReleaseAt( editor, press );
        Assert.IsFalse( Grabbed( editor ) );
        Assert.IsNull( Selected( editor ), "deselected during the hold stays deselected" );
        Assert.AreEqual( undos + 1, Undos( editor ) );
      } );
    }



    // ================================================================
    // 6. A hover or a click is not a resize
    // ================================================================

    [TestMethod]
    public void TestAClickOnAGripDoesWhatAClickThereAlwaysDid()
    {
      // P sits right next to the marker's right side, Q a few squares away.
      WithEditor( BuildProject( Marker( 6, 4, 4, 3 ), Marker( 10, 5, 1, 1 ), Marker( 15, 9, 1, 1 ) ), ( editor, map ) =>
      {
        var m = map.Markers[0];
        var p = map.Markers[1];
        var canvas = new CanvasMap( editor );
        var f = canvas.Footprint( m );
        var pf = canvas.Footprint( p );
        int undos = Undos( editor );

        // clicking an unselected marker near its side selects it - and the
        // side is a grip from that moment on, before the mouse moves again
        AssertCursor( Cursors.Default, editor, RightGrip( f ), "not selected yet" );
        PressAt( editor, RightGrip( f ) );
        Assert.IsFalse( Grabbed( editor ), "not selected yet: an ordinary press on the marker" );
        ReleaseAt( editor, RightGrip( f ) );
        Assert.AreSame( m, Selected( editor ), "the click selected it" );
        Assert.AreEqual( "SizeWE", Name( Picture( editor ).Cursor ), "and the mouse is on its right side" );

        // the outer half of the right grip lies on P's square
        Select( editor, m );
        var onNeighbour = new Point( f.Right + 2, Middle( pf ).Y );
        AssertCursor( Cursors.SizeWE, editor, onNeighbour, "the grip wins the hover" );
        Drag( editor, onNeighbour );
        Assert.AreSame( p, Selected( editor ), "a click there still selects the marker under the mouse" );

        // a click on the half inside the footprint is a click on the marker
        Select( editor, m );
        Drag( editor, RightGrip( f ) );
        Assert.AreSame( m, Selected( editor ), "a click on its own side keeps it selected" );
        Assert.AreEqual( "SizeWE", Name( Picture( editor ).Cursor ), "and the mouse is still on that side" );

        // a click on the outer half over empty ground deselects, as ever
        var onEmptyGround = new Point( f.Left - 3, Middle( f ).Y );
        AssertCursor( Cursors.SizeWE, editor, onEmptyGround, "left side, from outside" );
        Drag( editor, onEmptyGround );
        Assert.IsNull( Selected( editor ), "a click next to the marker deselects it" );

        // a press that travels without reaching the next square is a drag
        // that changed nothing - not a click
        Select( editor, m );
        Drag( editor, onEmptyGround, canvas.Travelled( onEmptyGround, 3, 0 ) );
        Assert.AreSame( m, Selected( editor ), "a short drag is not a click: the selection stays" );

        AssertFootprint( 6, 4, 4, 3, m, "none of that resized anything" );
        AssertFootprint( 10, 5, 1, 1, p, "or moved the neighbour" );
        Assert.AreEqual( undos, Undos( editor ), "no undo step" );
        Assert.IsFalse( editor.Modified, "selecting is looking around" );
      } );
    }



    // ================================================================
    // 7. Only the ONE selected marker
    // ================================================================

    [TestMethod]
    public void TestOnlyASingleSelectedMarkerHasGrips()
    {
      WithEditor( BuildProject( Marker( 6, 4, 4, 3 ), Marker( 13, 4, 2, 3 ) ), ( editor, map ) =>
      {
        var m = map.Markers[0];
        var n = map.Markers[1];
        var canvas = new CanvasMap( editor );
        var grip = RightGrip( canvas.Footprint( m ) );
        var outside = new Point( canvas.Footprint( m ).Right + 2, grip.Y );
        int undos = Undos( editor );

        // nothing selected
        AssertCursor( Cursors.Default, editor, grip, "nothing selected" );
        PressAt( editor, outside );
        Assert.IsFalse( Grabbed( editor ), "nothing selected: nothing to grab" );
        ReleaseAt( editor, outside );

        // two selected
        Invoke( editor, "SetMarkerSelection", new List<StudioMapProject.Marker> { m, n } );
        Assert.IsNull( Selected( editor ), "a multi-selection has no single selected marker" );
        Assert.AreEqual( 2, Get<List<StudioMapProject.Marker>>( editor, "m_SelectedMarkers" ).Count );
        AssertCursor( Cursors.Default, editor, grip, "two markers selected" );
        AssertCursor( Cursors.Default, editor, outside, "two markers selected, from outside" );
        AssertCursor( Cursors.Default, editor, RightGrip( canvas.Footprint( n ) ), "the other member" );
        MoveTo( editor, outside );
        PressAt( editor, outside );
        Assert.IsFalse( Grabbed( editor ), "two selected: no side can be grabbed" );
        MoveTo( editor, canvas.Travelled( outside, 16, 0 ), MouseButtons.Left );
        ReleaseAt( editor, canvas.Travelled( outside, 16, 0 ) );
        AssertFootprint( 6, 4, 4, 3, m, "two selected: no resize" );
        AssertFootprint( 13, 4, 2, 3, n, "two selected: no resize" );

        // exactly one selected: the control case
        Select( editor, m );
        AssertCursor( Cursors.SizeWE, editor, grip, "one marker selected" );
        AssertCursor( Cursors.Default, editor, RightGrip( canvas.Footprint( n ) ), "a marker that is not the selected one has no grip" );

        // ... but not with another tool
        SetToolMode( editor, "SINGLE_TILE" );
        AssertCursor( Cursors.Default, editor, grip, "another tool" );
        SetToolMode( editor, "MARKER" );
        AssertCursor( Cursors.SizeWE, editor, grip, "the marker tool again" );

        // ... not on a layer that is hidden
        map.Layers[0].Visible = false;
        AssertCursor( Cursors.Default, editor, grip, "the marker's layer is hidden" );
        map.Layers[0].Visible = true;

        // ... not while a paste is waiting for its click
        FieldOf( editor, "m_FloatingMarkers" ).SetValue( editor, new List<StudioMapProject.Marker> { new StudioMapProject.Marker() } );
        AssertCursor( Cursors.Default, editor, grip, "a marker paste is armed" );
        FieldOf( editor, "m_FloatingMarkers" ).SetValue( editor, null );

        // ... and not on a read-only revision
        FieldOf( editor, "m_IsViewingRevision" ).SetValue( editor, true );
        AssertCursor( Cursors.Default, editor, grip, "a revision is read-only" );
        PressAt( editor, outside );
        Assert.IsFalse( Grabbed( editor ), "a revision is read-only: nothing to grab" );
        ReleaseAt( editor, outside );
        FieldOf( editor, "m_IsViewingRevision" ).SetValue( editor, false );

        Select( editor, m );
        AssertCursor( Cursors.SizeWE, editor, grip, "all clear again" );
        AssertFootprint( 6, 4, 4, 3, m, "nothing was resized" );
        AssertFootprint( 13, 4, 2, 3, n, "nothing was resized" );
        Assert.AreEqual( undos, Undos( editor ), "no undo step" );
        Assert.IsFalse( editor.Modified );
      } );
    }



    [TestMethod]
    public void TestAPressWithShiftOrCtrlIsNotAGrab()
    {
      // Shift places a marker or starts the corner resize, Ctrl toggles the
      // multi-selection: both keep their meaning on a grip.
      WithEditor( BuildProject( Marker( 6, 4, 4, 3 ) ), ( editor, map ) =>
      {
        var m = map.Markers[0];
        Select( editor, m );
        var grip = RightGrip( new CanvasMap( editor ).Footprint( m ) );

        foreach ( var held in new[] { Keys.Shift, Keys.Control, Keys.Shift | Keys.Control, Keys.Control | Keys.Alt } )
        {
          Assert.IsFalse( (bool)Invoke( editor, "TryBeginMarkerEdgeResize", grip.X, grip.Y, held ), held + ": not a grab" );
          Assert.IsFalse( Grabbed( editor ), held + ": nothing grabbed" );
          Assert.IsNull( Invoke( editor, "MarkerEdgeCursorAt", (Point?)grip, held, MouseButtons.None ), held + ": no resize cursor" );
        }

        Assert.AreEqual( "SizeWE", Name( (Cursor)Invoke( editor, "MarkerEdgeCursorAt", (Point?)grip, Keys.None, MouseButtons.None ) ), "no modifier" );
        Assert.AreEqual( "SizeWE", Name( (Cursor)Invoke( editor, "MarkerEdgeCursorAt", (Point?)grip, Keys.Alt, MouseButtons.None ) ), "Alt does not matter" );
        Assert.IsNull( Invoke( editor, "MarkerEdgeCursorAt", (Point?)grip, Keys.None, MouseButtons.Left ), "a button is down already" );
        Assert.IsNull( Invoke( editor, "MarkerEdgeCursorAt", null, Keys.None, MouseButtons.None ), "the mouse is not over the canvas" );

        Assert.IsTrue( (bool)Invoke( editor, "TryBeginMarkerEdgeResize", grip.X, grip.Y, Keys.None ), "a plain press grabs" );
        Assert.IsTrue( Grabbed( editor ) );
        ReleaseAt( editor, grip );
        Assert.IsFalse( Grabbed( editor ) );
        Assert.IsFalse( editor.Modified );
      } );
    }
  }
}
