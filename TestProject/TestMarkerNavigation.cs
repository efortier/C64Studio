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
using StudioCore = studio::RetroDevStudio.StudioCore;
using StudioMapProject = studio::RetroDevStudio.Formats.MapProject;
using MapEditor = studio::RetroDevStudio.Documents.MapEditor;
using CollapsiblePanel = studio::RetroDevStudio.Controls.CollapsiblePanel;
using DlgChooseMarker = studio::RetroDevStudio.Dialogs.DlgChooseMarker;



namespace TestProject
{
  /// <summary>
  /// Marker link navigation on the map editor: the two arrow buttons on the
  /// marker toolbar follow a marker's "Link to ID" (right arrow) or go back to
  /// a marker that links to the selected one (left arrow, asking which one
  /// when several do), and the marker resize buttons live in the sidebar's
  /// foldable "Markers" panel below "Sprites".
  ///
  /// Everything runs a REAL MapEditor (handles created, never Show()n) and
  /// presses the real buttons, so the Designer wiring is under test too. The
  /// fixture is built with the plain MapProject and written to a file; what
  /// comes back out of the editor is a StudioMapProject (C64Models is a
  /// shared project, so the model types exist twice).
  /// </summary>
  [TestClass]
  public class TestMarkerNavigation
  {
    // ---------------------------------------------------------------- harness

    /// <summary>The editor with its two questions answered by the test.</summary>
    private class AnsweringMapEditor : MapEditor
    {
      /// <summary>Picks the marker to return from the candidates; null = the user cancels.</summary>
      public Func<List<StudioMapProject.Marker>, StudioMapProject.Marker>   Answer = Candidates => null;
      public int                                                           Asked = 0;
      public string                                                        AskedQuestion = null;
      public List<StudioMapProject.Marker>                                 AskedCandidates = null;
      public List<string>                                                  Failures = new List<string>();

      public AnsweringMapEditor( StudioCore Core ) :
        base( Core )
      {
      }

      protected override StudioMapProject.Marker AskWhichMarkerToGoTo( string Question, List<StudioMapProject.Marker> Candidates )
      {
        ++Asked;
        AskedQuestion   = Question;
        AskedCandidates = new List<StudioMapProject.Marker>( Candidates );
        return Answer( Candidates );
      }

      protected override void ReportMarkerNavigationFailed( string Message )
      {
        Failures.Add( Message );
      }
    }



    /// <summary>
    /// One map with a little trigger chain on it:
    ///   A (ID 1) -> B (ID 2) -> C (ID 3), E (ID 4) -> B as well,
    ///   D has neither an ID nor a link, F (ID 5) links to an ID nobody has.
    /// A, C, D and F are Doors, B and E are Exits, so following the chain
    /// also changes the marker type shown on the toolbar.
    /// </summary>
    private static MapProject BuildProject( int MapWidth = 40, int MapHeight = 25 )
    {
      var project = new MapProject();
      project.BackgroundColor = 0;
      for ( int t = 0; t < 3; ++t )
      {
        var tile = new MapProject.Tile() { Index = t, Name = "Tile" + t, Passable = true };
        tile.Chars.Resize( 1, 1 );
        tile.Chars[0, 0] = new MapProject.TileChar { Character = (byte)t, Color = (byte)( 1 + t ) };
        project.Charsets[0].Tiles.Add( tile );
      }
      project.MarkerTypes.Add( new MapProject.MarkerType() { ID = 0, Name = "Door", TagID = 1 } );
      project.MarkerTypes.Add( new MapProject.MarkerType() { ID = 1, Name = "Exit", TagID = 2, Color = 3 } );

      var map = new MapProject.Map() { Name = "Alpha", TileSpacingX = 1, TileSpacingY = 1 };
      map.Tiles.Resize( MapWidth, MapHeight );
      map.CharBlockedOverrides.Resize( MapWidth, MapHeight );
      map.EnsureDefaultLayers();
      map.Markers.Add( new MapProject.Marker() { Type = 0, X = 2,  Y = 1,  LinkID = 1, LinkToID = 2 } );    // A
      map.Markers.Add( new MapProject.Marker() { Type = 1, X = 5,  Y = 3,  LinkID = 2, LinkToID = 3, Value1 = 7 } );    // B
      map.Markers.Add( new MapProject.Marker() { Type = 0, X = 8,  Y = 5,  LinkID = 3, LinkToID = 0 } );    // C
      map.Markers.Add( new MapProject.Marker() { Type = 0, X = 1,  Y = 7,  LinkID = 0, LinkToID = 0 } );    // D
      map.Markers.Add( new MapProject.Marker() { Type = 1, X = 3,  Y = 0,  LinkID = 4, LinkToID = 2 } );    // E
      map.Markers.Add( new MapProject.Marker() { Type = 0, X = 10, Y = 10, LinkID = 5, LinkToID = 99 } );   // F
      project.Maps.Add( map );
      project.CurrentMapIndex = 0;
      return project;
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
      for ( var type = Owner.GetType().BaseType; ( field == null ) && ( type != null ); type = type.BaseType )
      {
        // private fields of a base class (the AnsweringMapEditor derives from MapEditor)
        field = type.GetField( Name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public );
      }
      Assert.IsNotNull( field, "field '" + Name + "' not found" );
      return field;
    }



    private static T Get<T>( object Owner, string Name )
    {
      return (T)FieldOf( Owner, Name ).GetValue( Owner );
    }



    private static MethodInfo MethodOf( object Owner, string Name )
    {
      MethodInfo method = null;
      for ( var type = Owner.GetType(); ( method == null ) && ( type != null ); type = type.BaseType )
      {
        method = type.GetMethod( Name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly );
      }
      Assert.IsNotNull( method, "method '" + Name + "' not found" );
      return method;
    }



    private static object Invoke( object Owner, string Name, params object[] Args )
    {
      return MethodOf( Owner, Name ).Invoke( Owner, Args );
    }



    /// <summary>Presses a button the way a click does: it has to be enabled, and its Click handlers run.</summary>
    private static void Press( Control Button )
    {
      Assert.IsTrue( Button.Enabled, Button.Name + " is enabled" );
      typeof( Control ).GetMethod( "OnClick", BindingFlags.Instance | BindingFlags.NonPublic )
                       .Invoke( Button, new object[] { EventArgs.Empty } );
      Application.DoEvents();
    }



    private static void SetProperty( object Control, string Name, object Value )
    {
      var property = Control.GetType().GetProperty( Name );
      Assert.IsNotNull( property, Control.GetType().Name + " has no " + Name );
      property.SetValue( Control, Value );
      Application.DoEvents();
    }



    /// <summary>Switches to the marker tool through its real toolbar button.</summary>
    private static void UseMarkerTool( MapEditor Editor )
    {
      SetProperty( Get<Control>( Editor, "btnToolMarker" ), "Checked", true );
      Assert.AreEqual( "MARKER", FieldOf( Editor, "m_ToolMode" ).GetValue( Editor ).ToString(), "the marker tool is active" );
    }



    private static StudioMapProject.Marker ByID( StudioMapProject.Map Map, int LinkID )
    {
      return Map.Markers.Single( m => m.LinkID == LinkID );
    }



    private static StudioMapProject.Marker Selected( MapEditor Editor )
    {
      return (StudioMapProject.Marker)FieldOf( Editor, "m_SelectedMarker" ).GetValue( Editor );
    }



    private static Control Back( MapEditor Editor )
    {
      return Get<Control>( Editor, "btnMarkerNavigateBack" );
    }



    private static Control Forward( MapEditor Editor )
    {
      return Get<Control>( Editor, "btnMarkerNavigateForward" );
    }



    /// <summary>No two of the controls share a pixel.</summary>
    private static void AssertNoOverlap( IEnumerable<Control> Controls, string Where )
    {
      var list = Controls.ToList();
      for ( int i = 0; i < list.Count; ++i )
      {
        for ( int j = i + 1; j < list.Count; ++j )
        {
          Assert.IsFalse( list[i].Bounds.IntersectsWith( list[j].Bounds ),
                          Where + ": " + list[i].Name + " " + list[i].Bounds + " overlaps " + list[j].Name + " " + list[j].Bounds );
        }
      }
    }



    /// <summary>Whether the marker's whole footprint is inside the map view, by the renderer's own formula.</summary>
    private static bool IsOnScreen( MapEditor Editor, StudioMapProject.Marker Marker )
    {
      var picture = Get<object>( Editor, "pictureEditor" );
      var page = picture.GetType().GetProperty( "DisplayPage" ).GetValue( picture );
      int viewWidth  = (int)page.GetType().GetProperty( "Width" ).GetValue( page );
      int viewHeight = (int)page.GetType().GetProperty( "Height" ).GetValue( page );
      var offsets = new object[] { 0, 0 };
      MethodOf( Editor, "GetMapRenderOffsets" ).Invoke( Editor, offsets );
      int left = (int)offsets[0] + ( Marker.X - Get<int>( Editor, "m_CurEditorOffsetX" ) ) * 8;
      int top  = (int)offsets[1] + ( Marker.Y - Get<int>( Editor, "m_CurEditorOffsetY" ) ) * 8;
      return ( left >= 0 ) && ( top >= 0 )
          && ( left + Marker.Width * 8 <= viewWidth )
          && ( top + Marker.Height * 8 <= viewHeight );
    }



    /// <summary>Opens a project in a real editor (handles created, never shown), marker tool on, and runs Body.</summary>
    private static void WithEditor( MapProject Project, Action<AnsweringMapEditor, StudioMapProject.Map> Body )
    {
      StudioTestHost.RunOnSta( () =>
      {
        string path = Path.Combine( Path.GetTempPath(), "C64StudioMarkerNav_" + Guid.NewGuid().ToString( "N" ) + ".mapproject" );
        File.WriteAllBytes( path, Project.SaveToBuffer().Data() );
        try
        {
          using ( var editor = new AnsweringMapEditor( StudioTestHost.CreateCore() ) )
          {
            editor.DocumentInfo.DocumentFilename = path;
            Assert.IsTrue( editor.LoadDocument(), "the project loads" );
            CreateHandles( editor );
            Application.DoEvents();

            var map = Get<StudioMapProject.Map>( editor, "m_CurrentMap" );
            Assert.IsNotNull( map, "the editor has a current map" );
            UseMarkerTool( editor );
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
    // 1. Where the controls live
    // ================================================================

    [TestMethod]
    public void TestTheMarkersPanelSitsBelowSpritesAndHoldsTheResizeButtons()
    {
      WithEditor( BuildProject(), ( editor, map ) =>
      {
        var sidebar = Get<Control>( editor, "flowLayoutPanel3" );
        var sprites = Get<CollapsiblePanel>( editor, "collapsiblePanelSprites" );
        var markers = Get<CollapsiblePanel>( editor, "collapsiblePanelMarkers" );

        Assert.AreEqual( "Markers", markers.Title );
        Assert.AreSame( sidebar, markers.Parent, "the panel is part of the sidebar flow" );
        Assert.AreEqual( sidebar.Controls.IndexOf( sprites ) + 1, sidebar.Controls.IndexOf( markers ), "right after the Sprites panel" );
        Assert.IsTrue( markers.Collapsed, "folded at start, like its neighbours" );
        Assert.IsTrue( markers.Top >= sprites.Bottom, "below the Sprites panel" );
        Assert.AreEqual( sprites.Left, markers.Left );
        Assert.AreEqual( sprites.Width, markers.Width );

        var buttons = new[] { "btnMarkerWidthInc", "btnMarkerWidthDec", "btnMarkerHeightInc", "btnMarkerHeightDec" }
                      .Select( name => Get<Control>( editor, name ) ).ToList();
        CollectionAssert.AreEqual( new[] { "Width +", "Width −", "Height +", "Height −" },
                                   buttons.Select( b => b.Text ).ToList(), "named for what they do" );
        foreach ( var button in buttons )
        {
          Assert.AreSame( markers, button.Parent, button.Name + " lives in the Markers panel" );
        }
        CollectionAssert.AreEquivalent( buttons, markers.Controls.Cast<Control>().ToList(), "and nothing else does" );

        // Unfolded, every button is fully inside the panel's body (below the
        // header strip) and no two of them touch.
        markers.Collapsed = false;
        Application.DoEvents();
        Assert.AreEqual( markers.ExpandedHeight, markers.Height );
        var body = new Rectangle( 0, markers.HeaderHeight, markers.ClientSize.Width, markers.ClientSize.Height - markers.HeaderHeight );
        foreach ( var button in buttons )
        {
          Assert.IsTrue( body.Contains( button.Bounds ), button.Name + " " + button.Bounds + " is inside the panel body " + body );
        }
        AssertNoOverlap( buttons, "Markers panel" );

        // Unfolding Sprites pushes the Markers panel down instead of covering it.
        sprites.Collapsed = false;
        Application.DoEvents();
        Assert.IsTrue( markers.Top >= sprites.Bottom, "Markers stays below an unfolded Sprites panel" );
      } );
    }



    [TestMethod]
    public void TestTheToolbarHasTheTwoArrowsWhereTheResizeButtonsWere()
    {
      WithEditor( BuildProject(), ( editor, map ) =>
      {
        var toolbar = Get<Control>( editor, "flowLayoutPanel4" );
        var delete  = Get<Control>( editor, "btnDeleteSelectedMarker" );
        var back    = Back( editor );
        var forward = Forward( editor );

        // Heavy block arrows (U+1F844 / U+1F846): the plain U+2190 / U+2192 arrows were hairlines on the button.
        Assert.AreEqual( char.ConvertFromUtf32( 0x1F844 ), back.Text, "a heavy left arrow" );
        Assert.AreEqual( char.ConvertFromUtf32( 0x1F846 ), forward.Text, "a heavy right arrow" );
        Assert.AreSame( toolbar, back.Parent );
        Assert.AreSame( toolbar, forward.Parent );
        int deleteIndex = toolbar.Controls.IndexOf( delete );
        Assert.AreEqual( deleteIndex + 1, toolbar.Controls.IndexOf( back ), "left arrow first, in the old H+ spot" );
        Assert.AreEqual( deleteIndex + 2, toolbar.Controls.IndexOf( forward ), "right arrow next to it" );
        Assert.AreEqual( deleteIndex + 3, toolbar.Controls.IndexOf( Get<Control>( editor, "checkMarkerAutoDisableGroup" ) ) );
        foreach ( var name in new[] { "btnMarkerWidthInc", "btnMarkerWidthDec", "btnMarkerHeightInc", "btnMarkerHeightDec" } )
        {
          Assert.IsFalse( toolbar.Controls.Contains( Get<Control>( editor, name ) ), name + " left the toolbar" );
        }

        // The toolbar is one row: nothing wraps, nothing is cut off, nothing overlaps.
        var children = toolbar.Controls.Cast<Control>().ToList();
        foreach ( var child in children )
        {
          Assert.IsTrue( toolbar.ClientRectangle.Contains( child.Bounds ),
                         child.Name + " " + child.Bounds + " is inside the toolbar " + toolbar.ClientRectangle );
        }
        AssertNoOverlap( children, "marker toolbar" );
        Assert.IsTrue( back.Left >= delete.Right, "left arrow right of the delete button" );
        Assert.IsTrue( forward.Left >= back.Right, "right arrow right of the left arrow" );
        Assert.AreEqual( delete.Top, back.Top );
        Assert.AreEqual( delete.Top, forward.Top );
        Assert.AreEqual( delete.Height, back.Height );
        Assert.AreEqual( back.Size, forward.Size );
      } );
    }



    // ================================================================
    // 2. When the arrows are enabled
    // ================================================================

    [TestMethod]
    public void TestTheArrowsFollowTheSelectedMarkersLinks()
    {
      WithEditor( BuildProject(), ( editor, map ) =>
      {
        var back    = Back( editor );
        var forward = Forward( editor );
        var d = map.Markers.Single( m => ( m.X == 1 ) && ( m.Y == 7 ) );

        Assert.IsFalse( back.Enabled, "nothing selected" );
        Assert.IsFalse( forward.Enabled, "nothing selected" );

        Invoke( editor, "SelectMarker", ByID( map, 1 ) );     // A: links to 2, nobody links to 1
        Assert.IsFalse( back.Enabled, "no marker links to A" );
        Assert.IsTrue( forward.Enabled, "A has a Link to ID" );

        Invoke( editor, "SelectMarker", ByID( map, 2 ) );     // B: linked from A and E, links to 3
        Assert.IsTrue( back.Enabled, "A and E link to B" );
        Assert.IsTrue( forward.Enabled, "B has a Link to ID" );

        Invoke( editor, "SelectMarker", ByID( map, 3 ) );     // C: linked from B, links nowhere
        Assert.IsTrue( back.Enabled, "B links to C" );
        Assert.IsFalse( forward.Enabled, "C's Link to ID is 0" );

        Invoke( editor, "SelectMarker", d );                  // D: ID 0 - the other 'Link to ID 0' markers do not link to it
        Assert.IsFalse( back.Enabled, "ID 0 is no ID: nothing links to D" );
        Assert.IsFalse( forward.Enabled, "D links nowhere" );

        Invoke( editor, "SelectMarker", ByID( map, 5 ) );     // F: links to an ID nobody has
        Assert.IsTrue( forward.Enabled, "a Link to ID is enough, even a dangling one" );

        // several markers selected: no single current marker
        Invoke( editor, "SetMarkerSelection", new List<StudioMapProject.Marker> { ByID( map, 2 ), ByID( map, 3 ) } );
        Assert.IsFalse( back.Enabled, "multi-selection" );
        Assert.IsFalse( forward.Enabled, "multi-selection" );

        Invoke( editor, "SelectMarker", ByID( map, 2 ) );
        Assert.IsTrue( back.Enabled );
        Invoke( editor, "SelectMarker", new object[] { null } );
        Assert.IsFalse( back.Enabled, "deselected" );
        Assert.IsFalse( forward.Enabled, "deselected" );

        // leaving the marker tool drops the selection and with it the arrows
        Invoke( editor, "SelectMarker", ByID( map, 2 ) );
        SetProperty( Get<Control>( editor, "btnToolEntity" ), "Checked", true );
        Assert.IsFalse( back.Enabled, "not in marker mode" );
        Assert.IsFalse( forward.Enabled, "not in marker mode" );
      } );
    }



    [TestMethod]
    public void TestEditingALinkFieldUpdatesTheArrows()
    {
      WithEditor( BuildProject(), ( editor, map ) =>
      {
        var back    = Back( editor );
        var forward = Forward( editor );
        var d = map.Markers.Single( m => ( m.X == 1 ) && ( m.Y == 7 ) );

        Invoke( editor, "SelectMarker", d );
        Assert.IsFalse( back.Enabled );
        Assert.IsFalse( forward.Enabled );

        SetProperty( Get<Control>( editor, "editMarkerLinkToID" ), "Value", 2m );
        Assert.AreEqual( 2, d.LinkToID, "the spinner writes through" );
        Assert.IsTrue( forward.Enabled, "D links somewhere now" );
        Assert.IsFalse( back.Enabled );

        SetProperty( Get<Control>( editor, "editMarkerLinkID" ), "Value", 99m );
        Assert.AreEqual( 99, d.LinkID );
        Assert.IsTrue( back.Enabled, "F links to ID 99, which is D now" );

        SetProperty( Get<Control>( editor, "editMarkerLinkToID" ), "Value", 0m );
        Assert.IsFalse( forward.Enabled, "link removed again" );

        // Undo swaps the map's marker instances: the old selection points at
        // nothing, so there is nothing to navigate from.
        editor.DocumentInfo.UndoManager.Undo();
        Application.DoEvents();
        Assert.IsFalse( back.Enabled, "stale selection after undo" );
        Assert.IsFalse( forward.Enabled, "stale selection after undo" );
      } );
    }



    [TestMethod]
    public void TestHidingALayerTakesItsMarkersOutOfNavigation()
    {
      var project = BuildProject();
      project.Maps[0].Markers.Single( m => m.LinkID == 2 ).LayerIndex = 2;    // B

      WithEditor( project, ( editor, map ) =>
      {
        var back = Back( editor );
        // The layer list runs top-down, so B's layer is found by the index its row carries.
        var layer2Row = Get<ListView>( editor, "listLayers" ).Items.Cast<ListViewItem>().Single( row => (int)row.Tag == 2 );

        Invoke( editor, "SelectMarker", ByID( map, 3 ) );     // C, linked from B only
        Assert.IsTrue( back.Enabled, "B is visible and links to C" );

        layer2Row.Checked = false;                  // the real ItemChecked path
        Application.DoEvents();
        Assert.AreSame( ByID( map, 3 ), Selected( editor ), "C is on another layer and stays selected" );
        Assert.IsFalse( back.Enabled, "B cannot be selected while its layer is hidden" );

        // A -> B: the arrow stays on (A has a Link to ID) and says why it goes nowhere.
        Invoke( editor, "SelectMarker", ByID( map, 1 ) );
        Press( Forward( editor ) );
        Assert.AreSame( ByID( map, 1 ), Selected( editor ), "the selection stays on A" );
        CollectionAssert.AreEqual( new[] { "The marker with ID 2 is on a hidden layer" }, editor.Failures );

        layer2Row.Checked = true;
        Application.DoEvents();
        Invoke( editor, "SelectMarker", ByID( map, 3 ) );
        Assert.IsTrue( back.Enabled, "back in reach once the layer shows again" );
      } );
    }



    // ================================================================
    // 3. Where the arrows go
    // ================================================================

    [TestMethod]
    public void TestTheRightArrowGoesToTheMarkerTheSelectedOneLinksTo()
    {
      WithEditor( BuildProject(), ( editor, map ) =>
      {
        var forward = Forward( editor );
        int undos = editor.DocumentInfo.UndoManager.NumUndos;

        Invoke( editor, "SelectMarker", ByID( map, 1 ) );
        Press( forward );
        Assert.AreSame( ByID( map, 2 ), Selected( editor ), "A -> B" );
        Assert.AreEqual( 1, Get<System.Collections.IList>( editor, "m_SelectedMarkers" ).Count, "exactly the target is selected" );
        // B is the current marker: the toolbar shows ITS fields
        Assert.AreEqual( 2m, Get<Control>( editor, "editMarkerLinkID" ).GetType().GetProperty( "Value" ).GetValue( Get<Control>( editor, "editMarkerLinkID" ) ) );
        Assert.AreEqual( 3m, Get<Control>( editor, "editMarkerLinkToID" ).GetType().GetProperty( "Value" ).GetValue( Get<Control>( editor, "editMarkerLinkToID" ) ) );
        Assert.AreEqual( 7m, Get<Control>( editor, "editMarkerValue1" ).GetType().GetProperty( "Value" ).GetValue( Get<Control>( editor, "editMarkerValue1" ) ) );

        Press( forward );
        Assert.AreSame( ByID( map, 3 ), Selected( editor ), "B -> C" );
        Assert.IsFalse( forward.Enabled, "the chain ends at C" );

        Assert.AreEqual( 0, editor.Asked, "one target each time: no question" );
        Assert.AreEqual( 0, editor.Failures.Count );
        Assert.IsFalse( editor.Modified, "following links is looking around" );
        Assert.AreEqual( undos, editor.DocumentInfo.UndoManager.NumUndos, "and adds no undo step" );
      } );
    }



    [TestMethod]
    public void TestTheLeftArrowGoesBackAndAsksWhenSeveralMarkersLinkHere()
    {
      WithEditor( BuildProject(), ( editor, map ) =>
      {
        var back = Back( editor );
        var a = ByID( map, 1 );
        var b = ByID( map, 2 );
        var e = ByID( map, 4 );
        int undos = editor.DocumentInfo.UndoManager.NumUndos;

        // one marker links to C: straight there
        Invoke( editor, "SelectMarker", ByID( map, 3 ) );
        Press( back );
        Assert.AreSame( b, Selected( editor ), "C <- B" );
        Assert.AreEqual( 0, editor.Asked, "a single way back needs no question" );

        // two markers link to B: the user is asked, and may cancel
        editor.Answer = Candidates => null;
        Press( back );
        Assert.AreEqual( 1, editor.Asked );
        CollectionAssert.AreEqual( new[] { e, a }, editor.AskedCandidates, "both linking markers, top to bottom" );
        Assert.AreEqual( "2 markers link to marker ID 2. Which one do you want to go back to?", editor.AskedQuestion );
        Assert.AreSame( b, Selected( editor ), "cancelled: the selection stays" );

        // ... or pick one
        editor.Answer = Candidates => Candidates.Single( m => m.LinkID == 1 );
        Press( back );
        Assert.AreEqual( 2, editor.Asked );
        Assert.AreSame( a, Selected( editor ), "the picked marker is current now" );
        Assert.IsFalse( back.Enabled, "nothing links to A" );

        Assert.IsFalse( editor.Modified, "going back is looking around" );
        Assert.AreEqual( undos, editor.DocumentInfo.UndoManager.NumUndos );
      } );
    }



    [TestMethod]
    public void TestSeveralMarkersWithTheLinkedIDAreAskedAboutToo()
    {
      var project = BuildProject();
      // a second marker that also calls itself ID 3 (IDs are not forced to be unique)
      project.Maps[0].Markers.Add( new MapProject.Marker() { Type = 1, X = 20, Y = 2, LinkID = 3 } );

      WithEditor( project, ( editor, map ) =>
      {
        var twin = map.Markers.Single( m => ( m.X == 20 ) && ( m.Y == 2 ) );
        editor.Answer = Candidates => twin;

        Invoke( editor, "SelectMarker", ByID( map, 2 ) );     // B links to 3
        Press( Forward( editor ) );
        Assert.AreEqual( 1, editor.Asked );
        Assert.AreEqual( 2, editor.AskedCandidates.Count );
        Assert.AreEqual( "2 markers have ID 3. Which one do you want to go to?", editor.AskedQuestion );
        Assert.AreSame( twin, Selected( editor ) );
      } );
    }



    [TestMethod]
    public void TestALinkToNowhereIsReportedAndKeepsTheSelection()
    {
      WithEditor( BuildProject(), ( editor, map ) =>
      {
        var f = ByID( map, 5 );
        Invoke( editor, "SelectMarker", f );
        Press( Forward( editor ) );
        Assert.AreSame( f, Selected( editor ), "nowhere to go: F stays selected" );
        CollectionAssert.AreEqual( new[] { "No marker with ID 99 on this map" }, editor.Failures );
        Assert.AreEqual( 0, editor.Asked );
        Assert.IsFalse( editor.Modified );
      } );
    }



    [TestMethod]
    public void TestAMarkerThatLinksToItselfGoesNowhere()
    {
      var project = BuildProject();
      project.Maps[0].Markers.Add( new MapProject.Marker() { Type = 0, X = 30, Y = 3, LinkID = 8, LinkToID = 8 } );

      WithEditor( project, ( editor, map ) =>
      {
        var loop = ByID( map, 8 );
        Invoke( editor, "SelectMarker", loop );
        Assert.IsFalse( Back( editor ).Enabled, "a marker is not its own way back" );
        Press( Forward( editor ) );
        Assert.AreSame( loop, Selected( editor ) );
        CollectionAssert.AreEqual( new[] { "No marker with ID 8 on this map" }, editor.Failures );
      } );
    }



    // ================================================================
    // 4. Scrolling the target into view
    // ================================================================

    [TestMethod]
    public void TestNavigatingScrollsAnOffScreenMarkerIntoView()
    {
      // A map far larger than the view, the linked marker in its far corner.
      var project = BuildProject( 250, 200 );
      var map0 = project.Maps[0];
      map0.Markers.Add( new MapProject.Marker() { Type = 0, X = 1,   Y = 1,   LinkID = 20, LinkToID = 21 } );
      map0.Markers.Add( new MapProject.Marker() { Type = 1, X = 240, Y = 190, LinkID = 21, Width = 2, Height = 2 } );

      WithEditor( project, ( editor, map ) =>
      {
        var near = ByID( map, 20 );
        var far  = ByID( map, 21 );
        Assert.IsTrue( IsOnScreen( editor, near ), "the test starts at the map's top left" );
        Assert.IsFalse( IsOnScreen( editor, far ), "the far marker really is off screen" );

        Invoke( editor, "SelectMarker", near );
        Press( Forward( editor ) );
        Assert.AreSame( far, Selected( editor ) );
        Assert.IsTrue( IsOnScreen( editor, far ), "the map scrolled the target into view" );
        Assert.AreEqual( Get<int>( editor, "m_CurEditorOffsetX" ), (int)Get<object>( editor, "mapHScroll" ).GetType().GetProperty( "Value" ).GetValue( Get<object>( editor, "mapHScroll" ) ),
                         "the scrollbar shows the new position" );
        Assert.AreEqual( Get<int>( editor, "m_CurEditorOffsetY" ), (int)Get<object>( editor, "mapVScroll" ).GetType().GetProperty( "Value" ).GetValue( Get<object>( editor, "mapVScroll" ) ) );

        Press( Back( editor ) );
        Assert.AreSame( near, Selected( editor ) );
        Assert.IsTrue( IsOnScreen( editor, near ), "and back again" );

        // a target that is on screen already leaves the scroll position alone
        int offsetX = Get<int>( editor, "m_CurEditorOffsetX" );
        int offsetY = Get<int>( editor, "m_CurEditorOffsetY" );
        Invoke( editor, "SelectMarker", ByID( map, 1 ) );
        Assert.IsTrue( IsOnScreen( editor, ByID( map, 2 ) ) );
        Press( Forward( editor ) );
        Assert.AreEqual( offsetX, Get<int>( editor, "m_CurEditorOffsetX" ), "no scrolling for a visible target" );
        Assert.AreEqual( offsetY, Get<int>( editor, "m_CurEditorOffsetY" ) );

        Assert.IsFalse( editor.Modified, "scrolling is view state" );
      } );
    }



    [TestMethod]
    public void TestTheScrollOffsetShowsTheCellSpan()
    {
      var method = typeof( MapEditor ).GetMethod( "ScrollOffsetShowingCells", BindingFlags.Static | BindingFlags.NonPublic );
      Assert.IsNotNull( method, "ScrollOffsetShowingCells not found" );
      Func<int, int, int, int, int, int, int, int> offsetFor = ( Cell, CellCount, Current, CellPixels, RenderOffset, ViewPixels, Max ) =>
        (int)method.Invoke( null, new object[] { Cell, CellCount, Current, CellPixels, RenderOffset, ViewPixels, Max } );

      // a 320 px view = 40 cells of 8 px
      Assert.AreEqual( 0,  offsetFor( 5,   1, 0,  8, 0, 320, 100 ), "visible: untouched" );
      Assert.AreEqual( 12, offsetFor( 51,  1, 12, 8, 0, 320, 100 ), "the last fully visible cell: untouched" );
      Assert.AreEqual( 33, offsetFor( 52,  1, 12, 8, 0, 320, 100 ), "one past the right edge: centred" );
      Assert.AreEqual( 81, offsetFor( 100, 1, 0,  8, 0, 320, 200 ), "off to the right: centred" );
      Assert.AreEqual( 70, offsetFor( 100, 1, 0,  8, 0, 320, 70 ),  "never past the scroll range" );
      Assert.AreEqual( 0,  offsetFor( 3,   1, 50, 8, 0, 320, 100 ), "near the left edge: scroll position 0" );
      Assert.AreEqual( 10, offsetFor( 10, 50, 0,  8, 0, 320, 100 ), "wider than the view: its first cell at the left edge" );
      Assert.AreEqual( 0,  offsetFor( 2,   1, 30, 8, 100, 320, 100 ), "a small, centred map scrolled away: back to 0" );
      // 2x2 tile spacing = 16 px cells, 20 of them in view
      Assert.AreEqual( 21, offsetFor( 30,  1, 0, 16, 0, 320, 100 ), "tile spacing counts" );
    }



    // ================================================================
    // 5. The moved resize buttons still resize
    // ================================================================

    [TestMethod]
    public void TestTheResizeButtonsInTheMarkersPanelResizeTheSelectedMarker()
    {
      WithEditor( BuildProject(), ( editor, map ) =>
      {
        var wider    = Get<Control>( editor, "btnMarkerWidthInc" );
        var narrower = Get<Control>( editor, "btnMarkerWidthDec" );
        var taller   = Get<Control>( editor, "btnMarkerHeightInc" );
        var shorter  = Get<Control>( editor, "btnMarkerHeightDec" );
        foreach ( var button in new[] { wider, narrower, taller, shorter } )
        {
          Assert.IsFalse( button.Enabled, button.Name + " needs a selected marker" );
        }

        var c = ByID( map, 3 );
        Invoke( editor, "SelectMarker", c );
        Press( wider );
        Assert.AreEqual( 2, c.Width );
        Press( taller );
        Press( taller );
        Assert.AreEqual( 3, c.Height );
        Press( shorter );
        Assert.AreEqual( 2, c.Height );
        Press( narrower );
        Assert.AreEqual( 1, c.Width );
        Assert.IsTrue( editor.Modified, "resizing IS an edit" );

        Invoke( editor, "SelectMarker", new object[] { null } );
        Assert.IsFalse( wider.Enabled, "deselected" );
      } );
    }



    // ================================================================
    // 6. The "which marker" dialog
    // ================================================================

    [TestMethod]
    public void TestTheWhichMarkerDialogListsTheCandidatesAndReturnsThePick()
    {
      StudioTestHost.RunOnSta( () =>
      {
        var rows = new List<string[]>
        {
          new[] { "4", "Exit", "3, 0", "Background", "0, 0, 0, 0" },
          new[] { "1", "Door", "2, 1", "Layer 2",    "9, 8, 7, 6" }
        };
        string question = "2 markers link to marker ID 2. Which one do you want to go back to?";

        using ( var dlg = new DlgChooseMarker( StudioTestHost.CreateCore(), question, rows ) )
        {
          CreateHandles( dlg );
          Application.DoEvents();
          var list = Get<ListView>( dlg, "listMarkers" );
          Assert.AreEqual( question, Get<Control>( dlg, "labelHeadline" ).Text );
          Assert.AreEqual( 5, list.Columns.Count );
          Assert.AreEqual( 2, list.Items.Count, "one row per candidate" );
          for ( int row = 0; row < rows.Count; ++row )
          {
            CollectionAssert.AreEqual( rows[row], list.Items[row].SubItems.Cast<ListViewItem.ListViewSubItem>().Select( s => s.Text ).ToList() );
          }
          Assert.IsTrue( list.Items[0].Selected, "the first candidate is preselected" );
          Assert.AreEqual( -1, dlg.ChosenIndex, "nothing chosen until the user says so" );

          // nothing overlaps and everything is inside the dialog
          var controls = dlg.Controls.Cast<Control>().ToList();
          Assert.AreEqual( 4, controls.Count );
          AssertNoOverlap( controls, "which-marker dialog" );
          foreach ( var control in controls )
          {
            Assert.IsTrue( dlg.ClientRectangle.Contains( control.Bounds ), control.Name + " is inside the dialog" );
          }

          list.Items[1].Selected = true;
          Application.DoEvents();
          MethodOf( dlg, "btnGoTo_Click" ).Invoke( dlg, new object[] { null } );
          Assert.AreEqual( 1, dlg.ChosenIndex, "the selected row is the pick" );
          Assert.AreEqual( DialogResult.OK, dlg.DialogResult );
        }

        using ( var dlg = new DlgChooseMarker( StudioTestHost.CreateCore(), question, rows ) )
        {
          CreateHandles( dlg );
          MethodOf( dlg, "listMarkers_DoubleClick" ).Invoke( dlg, new object[] { null, EventArgs.Empty } );
          Assert.AreEqual( 0, dlg.ChosenIndex, "double-clicking a row picks it" );
        }

        using ( var dlg = new DlgChooseMarker( StudioTestHost.CreateCore(), question, rows ) )
        {
          CreateHandles( dlg );
          MethodOf( dlg, "btnCancel_Click" ).Invoke( dlg, new object[] { null } );
          Assert.AreEqual( -1, dlg.ChosenIndex, "cancel picks nothing" );
          Assert.AreEqual( DialogResult.Cancel, dlg.DialogResult );
        }
      } );
    }
  }
}
