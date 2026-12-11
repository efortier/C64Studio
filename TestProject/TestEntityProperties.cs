extern alias studio;

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using GR.Memory;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetroDevStudio;
using RetroDevStudio.Formats;
using MapEditor = studio::RetroDevStudio.Documents.MapEditor;
using EntityTypePropertyBag = studio::RetroDevStudio.Documents.EntityTypePropertyBag;
using StudioMapProject = studio::RetroDevStudio.Formats.MapProject;



namespace TestProject
{
  /// <summary>
  /// Entity archetype properties: the record layout, the values on the types,
  /// save / load (new files, files from before the feature, stale values),
  /// the game-binary export (11-byte entity records pointing at one property
  /// record per type at the end of each file, the asm constants, the export
  /// validation) and the Entities tab (the schema list and buttons, the
  /// property grid over the selected type).
  /// </summary>
  [TestClass]
  public class TestEntityProperties
  {
    const int HDR_ENTITY_STRIDE    = 0x2E;
    const int HDR_MAP_ENTITY_COUNT = 0x2F;
    const int HDR_MAP_ENTITIES_LO  = 0x31;
    const int HDR_MAP_ENTITIES_HI  = 0x33;
    const int HDR_MAP_STRING_LO    = 0x36;

    const int TYPE_RAT     = 1;
    const int TYPE_GUARD   = 2;
    const int TYPE_UNUSED  = 3;
    const int TYPE_UNKNOWN = 77;
    const int MARKER_MESSAGE = 1;

    // ---------------------------------------------------------------- fixtures

    private static MapProject.EntityProperty Property( MapProject Project, string Name, MapProject.EntityPropertyKind Kind, string Symbol, string Description = "" )
    {
      var property = new MapProject.EntityProperty()
      {
        ID = Project.NextEntityPropertyID(), Name = Name, Kind = Kind, ExportSymbol = Symbol, Description = Description
      };
      Project.EntityProperties.Add( property );
      return property;
    }



    private static MapProject.EntityType Type( MapProject Project, int ID, string Name, int Tag, string Symbol )
    {
      var type = new MapProject.EntityType() { ID = ID, Name = Name, TagID = Tag, ExportSymbol = Symbol };
      Project.EntityTypes.Add( type );
      Project.Charsets[0].SetEntityTile( type, 0 );
      return type;
    }



    private static MapProject.Map AddMap( MapProject Project, string Name, int Width, int Height )
    {
      var map = new MapProject.Map() { Name = Name, CharsetIndex = 0, TileSpacingX = 1, TileSpacingY = 1 };
      map.MapID = Project.FindFreeMapID( null );
      map.Tiles.Resize( Width, Height );
      map.EnsureDefaultLayers();
      Project.Maps.Add( map );
      return map;
    }



    /// <summary>
    /// One tile; types Rat (tag 1), Guard (tag 2), Unused (tag 3); properties
    /// Max health (word), Speed (byte), One hit kill (bool), Scourge (bool):
    /// record = health at 0/1, speed at 2, flags at 3 (one hit bit 0, scourge
    /// bit 1), 4 bytes. Guard: 300 / 3 / one hit; Rat: 0 / 1 / scourge.
    /// </summary>
    private static MapProject BuildProject()
    {
      var project = new MapProject();
      var tile = new MapProject.Tile() { Name = "T0" };
      tile.Chars.Resize( 1, 1 );
      project.Charsets[0].Tiles.Add( tile );
      project.Charsets[0].ReindexTiles();

      var rat   = Type( project, TYPE_RAT, "Rat", 1, "RAT" );
      var guard = Type( project, TYPE_GUARD, "Guard", 2, "GUARD" );
      Type( project, TYPE_UNUSED, "Unused", 3, "UNUSED" );

      var health  = Property( project, "Max health", MapProject.EntityPropertyKind.WORD, "MAX_HEALTH", "Hit points at spawn." );
      var speed   = Property( project, "Speed", MapProject.EntityPropertyKind.BYTE, "SPEED" );
      var oneHit  = Property( project, "One hit kill", MapProject.EntityPropertyKind.BOOL, "ONE_HIT_KILL" );
      var scourge = Property( project, "Requires Scourge level 1", MapProject.EntityPropertyKind.BOOL, "SCOURGE_1" );

      MapProject.SetEntityPropertyValue( guard, health, 300 );
      MapProject.SetEntityPropertyValue( guard, speed, 3 );
      MapProject.SetEntityPropertyValue( guard, oneHit, 1 );
      MapProject.SetEntityPropertyValue( rat, speed, 1 );
      MapProject.SetEntityPropertyValue( rat, scourge, 1 );
      return project;
    }



    /// <summary>Alpha: two Guards, a Rat, an entity of an unknown type, and a message marker showing string 5 (so the file has a string block).</summary>
    private static MapProject.Map AddAlpha( MapProject Project )
    {
      Project.MarkerTypes.Add( new MapProject.MarkerType() { ID = MARKER_MESSAGE, Name = MapProject.MARKER_TYPE_SHOW_MAP_MESSAGE, TagID = 1, ExportSymbol = "MESSAGE" } );
      Project.MapStrings.Add( new MapProject.MapString() { Label = "WELCOME", StringID = 5 } );
      Project.MapStrings[0].Lines[0].Text = "HELLO";

      var alpha = AddMap( Project, "Alpha", 4, 3 );
      alpha.Markers.Add( new MapProject.Marker() { Type = MARKER_MESSAGE, X = 3, Y = 2, Value1 = 5 } );
      alpha.Entities.Add( new MapProject.Entity() { Type = TYPE_GUARD, X = 0, Y = 0 } );
      alpha.Entities.Add( new MapProject.Entity() { Type = TYPE_RAT, X = 1, Y = 0 } );
      alpha.Entities.Add( new MapProject.Entity() { Type = TYPE_GUARD, X = 2, Y = 1 } );
      alpha.Entities.Add( new MapProject.Entity() { Type = TYPE_UNKNOWN, X = 3, Y = 1 } );
      return alpha;
    }



    private static List<MapProject.GameBinaryMapFile> ExportFiles( MapProject Project )
    {
      List<string> errors;
      var files = Project.ExportAsGameBinaryFiles( "MAP_%d.bin", "", true, true, true, out errors );
      Assert.IsNotNull( files, string.Join( "\n", errors ) );
      Assert.AreEqual( 0, errors.Count );
      return files;
    }



    /// <summary>The entity records of exported map Index in Data: (record offset, tag, property record pointer).</summary>
    private static List<KeyValuePair<int, int>> EntityPointers( ByteBuffer Data, int Index, out int Stride )
    {
      Stride = Data.ByteAt( HDR_ENTITY_STRIDE );
      int count   = Data.ByteAt( Data.UInt16At( HDR_MAP_ENTITY_COUNT ) + Index );
      int records = Data.ByteAt( Data.UInt16At( HDR_MAP_ENTITIES_LO ) + Index ) | ( Data.ByteAt( Data.UInt16At( HDR_MAP_ENTITIES_HI ) + Index ) << 8 );
      var result = new List<KeyValuePair<int, int>>();
      for ( int i = 0; i < count; ++i )
      {
        int record = records + i * Stride;
        result.Add( new KeyValuePair<int, int>( Data.ByteAt( record + 1 ), Data.ByteAt( record + 9 ) | ( Data.ByteAt( record + 10 ) << 8 ) ) );
      }
      return result;
    }



    private static string Collapse( string Text )
    {
      return Regex.Replace( Text, @"[ \t]+", " " );
    }



    // ---------------------------------------------------------------- layout and values

    [TestMethod]
    public void TestLayoutPutsNumbersFirstThenFlagBits()
    {
      var project = new MapProject();
      var a = Property( project, "A", MapProject.EntityPropertyKind.BOOL, "A" );
      var b = Property( project, "B", MapProject.EntityPropertyKind.BYTE, "B" );
      var c = Property( project, "C", MapProject.EntityPropertyKind.WORD, "C" );
      var flags = new List<MapProject.EntityProperty>() { a };
      for ( int i = 0; i < 8; ++i )
      {
        flags.Add( Property( project, "F" + i, MapProject.EntityPropertyKind.BOOL, "F" + i ) );
      }

      int recordSize;
      var fields = project.EntityPropertyLayout( out recordSize );

      Assert.AreEqual( 5, recordSize, "1 byte + 2 bytes + 9 bits in 2 bytes" );
      Assert.AreEqual( 11, fields.Count, "2 numbers + 9 flags" );
      Assert.AreSame( b, fields[0].Property );
      Assert.AreEqual( 0, fields[0].Offset );
      Assert.AreEqual( 1, fields[0].Size );
      Assert.AreSame( c, fields[1].Property );
      Assert.AreEqual( 1, fields[1].Offset );
      Assert.AreEqual( 2, fields[1].Size );
      for ( int i = 0; i < 9; ++i )
      {
        var field = fields[2 + i];
        Assert.AreSame( flags[i], field.Property, "flag " + i );
        Assert.AreEqual( 3 + i / 8, field.Offset, "flag byte " + i );
        Assert.AreEqual( (byte)( 1 << ( i % 8 ) ), field.BitMask, "flag mask " + i );
        Assert.AreEqual( 1, field.Size );
      }
      Assert.AreEqual( 0, fields[0].BitMask );
      Assert.AreEqual( 0, fields[1].BitMask );
    }



    [TestMethod]
    public void TestValuesClampToTheKindAndDefaultToNoEntry()
    {
      var project = new MapProject();
      var type  = Type( project, 1, "Rat", 1, "RAT" );
      var flag  = Property( project, "Flag", MapProject.EntityPropertyKind.BOOL, "FLAG" );
      var small = Property( project, "Small", MapProject.EntityPropertyKind.BYTE, "SMALL" );
      var big   = Property( project, "Big", MapProject.EntityPropertyKind.WORD, "BIG" );

      Assert.AreEqual( 0, MapProject.EntityPropertyValueOf( type, big ), "unset reads as 0" );
      MapProject.SetEntityPropertyValue( type, flag, 5 );
      MapProject.SetEntityPropertyValue( type, small, 300 );
      MapProject.SetEntityPropertyValue( type, big, 70000 );
      Assert.AreEqual( 1, MapProject.EntityPropertyValueOf( type, flag ) );
      Assert.AreEqual( 255, MapProject.EntityPropertyValueOf( type, small ) );
      Assert.AreEqual( 65535, MapProject.EntityPropertyValueOf( type, big ) );
      Assert.AreEqual( 3, type.PropertyValues.Count );

      MapProject.SetEntityPropertyValue( type, small, -4 );
      Assert.AreEqual( 0, MapProject.EntityPropertyValueOf( type, small ) );
      Assert.IsFalse( type.PropertyValues.ContainsKey( small.ID ), "the default is stored as no entry" );

      // A stored value beyond the kind (the kind was changed) reads clamped.
      type.PropertyValues[small.ID] = 1000;
      Assert.AreEqual( 255, MapProject.EntityPropertyValueOf( type, small ) );

      var record = project.BuildEntityPropertyRecord( type );
      Assert.AreEqual( 4, (int)record.Length, "byte, word, one flag byte" );
      Assert.AreEqual( 255, record.ByteAt( 0 ) );
      Assert.AreEqual( 0xFF, record.ByteAt( 1 ) );
      Assert.AreEqual( 0xFF, record.ByteAt( 2 ) );
      Assert.AreEqual( 0x01, record.ByteAt( 3 ) );
    }



    [TestMethod]
    public void TestSymbolFromName()
    {
      Assert.AreEqual( "MAX_HEALTH", MapProject.EntityPropertySymbolFromName( "Max health" ) );
      Assert.AreEqual( "REQUIRES_SCOURGE_LEVEL_1_TO_TAKE_DAMAGE", MapProject.EntityPropertySymbolFromName( "Requires Scourge level 1 to take damage" ) );
      Assert.AreEqual( "ONE_HIT_KILL", MapProject.EntityPropertySymbolFromName( "  One-hit kill! " ) );
      Assert.AreEqual( "_1ST", MapProject.EntityPropertySymbolFromName( "1st" ) );
      Assert.AreEqual( "", MapProject.EntityPropertySymbolFromName( "***" ) );
      Assert.AreEqual( "", MapProject.EntityPropertySymbolFromName( null ) );
    }



    // ---------------------------------------------------------------- persistence

    [TestMethod]
    public void TestSaveLoadKeepsSchemaAndValuesAndDropsStaleOnes()
    {
      var project = BuildProject();
      // A value of a property the project does not define must not survive.
      project.EntityTypes[0].PropertyValues[99] = 7;

      var reloaded = new MapProject();
      Assert.IsTrue( reloaded.ReadFromBuffer( project.SaveToBuffer() ) );

      Assert.AreEqual( 4, reloaded.EntityProperties.Count );
      for ( int i = 0; i < 4; ++i )
      {
        Assert.AreEqual( project.EntityProperties[i].ID, reloaded.EntityProperties[i].ID, "ID " + i );
        Assert.AreEqual( project.EntityProperties[i].Name, reloaded.EntityProperties[i].Name, "name " + i );
        Assert.AreEqual( project.EntityProperties[i].Kind, reloaded.EntityProperties[i].Kind, "kind " + i );
        Assert.AreEqual( project.EntityProperties[i].ExportSymbol, reloaded.EntityProperties[i].ExportSymbol, "symbol " + i );
        Assert.AreEqual( project.EntityProperties[i].Description, reloaded.EntityProperties[i].Description, "description " + i );
      }
      var rat   = reloaded.EntityTypes.First( t => t.ID == TYPE_RAT );
      var guard = reloaded.EntityTypes.First( t => t.ID == TYPE_GUARD );
      Assert.AreEqual( 300, MapProject.EntityPropertyValueOf( guard, reloaded.EntityProperties[0] ) );
      Assert.AreEqual( 3, MapProject.EntityPropertyValueOf( guard, reloaded.EntityProperties[1] ) );
      Assert.AreEqual( 1, MapProject.EntityPropertyValueOf( guard, reloaded.EntityProperties[2] ) );
      Assert.AreEqual( 0, MapProject.EntityPropertyValueOf( guard, reloaded.EntityProperties[3] ) );
      Assert.AreEqual( 1, MapProject.EntityPropertyValueOf( rat, reloaded.EntityProperties[1] ) );
      Assert.AreEqual( 1, MapProject.EntityPropertyValueOf( rat, reloaded.EntityProperties[3] ) );
      Assert.IsFalse( rat.PropertyValues.ContainsKey( 99 ), "a value of an undefined property is dropped on load" );
      Assert.AreEqual( 2, rat.PropertyValues.Count );
      Assert.AreEqual( 3, guard.PropertyValues.Count );
    }



    [TestMethod]
    public void TestFileFromBeforePropertiesLoadsWithoutThem()
    {
      var project = BuildProject();
      var old = new MapProject();
      Assert.IsTrue( old.ReadFromBuffer( WithoutPropertyData( project.SaveToBuffer() ) ) );

      Assert.AreEqual( 0, old.EntityProperties.Count );
      Assert.AreEqual( 3, old.EntityTypes.Count, "the types themselves still load" );
      foreach ( var type in old.EntityTypes )
      {
        Assert.AreEqual( 0, type.PropertyValues.Count, type.Name );
      }
      Assert.AreEqual( 2, old.EntityTypes.First( t => t.ID == TYPE_GUARD ).TagID, "the fields before the values are intact" );
      int recordSize;
      Assert.AreEqual( 0, old.EntityPropertyLayout( out recordSize ).Count );
      Assert.AreEqual( 0, recordSize );
    }



    /// <summary>
    /// The project file as a build from before archetype properties wrote it:
    /// no MAP_ENTITY_PROPERTY chunks, and every MAP_ENTITY_TYPES chunk ends
    /// after PreviewCharsetIndex (the values' count and pairs cut off).
    /// </summary>
    private static ByteBuffer WithoutPropertyData( ByteBuffer File )
    {
      var result = new ByteBuffer();
      var reader = new GR.IO.MemoryReader( File );
      while ( true )
      {
        var chunk = new GR.IO.FileChunk();
        if ( !chunk.ReadFromStream( reader ) )
        {
          break;
        }
        if ( chunk.Type != FileChunkConstants.MAP_PROJECT_DATA )
        {
          result.Append( chunk.ToBuffer() );
          continue;
        }
        var projectData = new GR.IO.FileChunk( FileChunkConstants.MAP_PROJECT_DATA );
        var subReader   = chunk.MemoryReader();
        while ( true )
        {
          var sub = new GR.IO.FileChunk();
          if ( !sub.ReadFromStream( subReader ) )
          {
            break;
          }
          if ( sub.Type == FileChunkConstants.MAP_ENTITY_PROPERTY )
          {
            continue;
          }
          if ( sub.Type != FileChunkConstants.MAP_ENTITY_TYPES )
          {
            projectData.Append( sub.ToBuffer() );
            continue;
          }
          var typeReader = sub.MemoryReader();
          var oldType    = new GR.IO.FileChunk( FileChunkConstants.MAP_ENTITY_TYPES );
          oldType.AppendI32( typeReader.ReadInt32() );        // ID
          oldType.AppendString( typeReader.ReadString() );    // Name
          oldType.AppendString( typeReader.ReadString() );    // ExportSymbol
          oldType.AppendI32( typeReader.ReadInt32() );        // legacy tile
          oldType.AppendU8( typeReader.ReadUInt8() );         // TagID
          oldType.AppendU8( typeReader.ReadUInt8() );         // PreviewCharsetIndex
          projectData.Append( oldType.ToBuffer() );
        }
        result.Append( projectData.ToBuffer() );
      }
      return result;
    }



    // ---------------------------------------------------------------- export

    [TestMethod]
    public void TestExportedEntitiesPointAtTheirTypesRecordAtTheEndOfTheFile()
    {
      var project = BuildProject();
      AddAlpha( project );

      var file = ExportFiles( project )[0];
      var data = file.Data;
      int recordSize;
      project.EntityPropertyLayout( out recordSize );
      Assert.AreEqual( 4, recordSize );

      int stride;
      var pointers = EntityPointers( data, 0, out stride );
      Assert.AreEqual( 11, stride, "header entity stride" );
      Assert.AreEqual( 4, pointers.Count );

      // Records: Rat (tag 1) then Guard (tag 2) - Unused is placed nowhere.
      int blockStart = (int)data.Length - 2 * recordSize;
      Assert.AreEqual( blockStart, file.Layout.EntityPropertiesOffset, "the records are the last bytes of the file" );
      Assert.AreEqual( recordSize, file.Layout.EntityPropertyRecordSize );
      Assert.IsTrue( blockStart > data.UInt16At( HDR_MAP_STRING_LO ), "after the map strings" );
      int ratRecord   = blockStart;
      int guardRecord = blockStart + recordSize;
      Assert.AreEqual( 2, file.Layout.EntityPropertyRecords.Count );
      Assert.AreEqual( TYPE_RAT, file.Layout.EntityPropertyRecords[0].Type.ID );
      Assert.AreEqual( ratRecord, file.Layout.EntityPropertyRecords[0].Offset );
      Assert.AreEqual( TYPE_GUARD, file.Layout.EntityPropertyRecords[1].Type.ID );
      Assert.AreEqual( guardRecord, file.Layout.EntityPropertyRecords[1].Offset );

      // Entity records are sorted by tag: unknown (tag 0), Rat, Guard, Guard.
      Assert.AreEqual( 0, pointers[0].Key );
      Assert.AreEqual( 0, pointers[0].Value, "an entity of an unknown type points nowhere" );
      Assert.AreEqual( 1, pointers[1].Key );
      Assert.AreEqual( ratRecord, pointers[1].Value );
      Assert.AreEqual( 2, pointers[2].Key );
      Assert.AreEqual( guardRecord, pointers[2].Value );
      Assert.AreEqual( 2, pointers[3].Key );
      Assert.AreEqual( guardRecord, pointers[3].Value, "two entities of one type share its record" );
      for ( int i = 0; i < 4; ++i )
      {
        Assert.AreEqual( pointers[i].Value, file.Layout.Maps[0].Entities[i].PropertiesOffset, "layout pointer " + i );
        Assert.AreEqual( file.Layout.Maps[0].EntitiesOffset + i * 11, file.Layout.Maps[0].Entities[i].Offset, "layout offset " + i );
      }
      Assert.AreEqual( 11, file.Layout.EntityStride );

      // Guard: health 300 ($012C) at 0/1, speed 3 at 2, flags %01 (one hit kill) at 3.
      Assert.AreEqual( 0x2C, data.ByteAt( guardRecord + 0 ) );
      Assert.AreEqual( 0x01, data.ByteAt( guardRecord + 1 ) );
      Assert.AreEqual( 3, data.ByteAt( guardRecord + 2 ) );
      Assert.AreEqual( 0x01, data.ByteAt( guardRecord + 3 ) );
      // Rat: health 0, speed 1, flags %10 (scourge).
      Assert.AreEqual( 0, data.ByteAt( ratRecord + 0 ) );
      Assert.AreEqual( 0, data.ByteAt( ratRecord + 1 ) );
      Assert.AreEqual( 1, data.ByteAt( ratRecord + 2 ) );
      Assert.AreEqual( 0x02, data.ByteAt( ratRecord + 3 ) );
    }



    [TestMethod]
    public void TestMultiMapFileHoldsOneRecordPerTypeUsedInTheFile()
    {
      var project = BuildProject();
      AddAlpha( project );
      var bravo = AddMap( project, "Bravo", 2, 2 );
      bravo.Entities.Add( new MapProject.Entity() { Type = TYPE_UNUSED, X = 0, Y = 0 } );

      // One file with both maps: Rat, Guard and Unused each get a record.
      var data = project.ExportAsGameBinary( true, true, true );
      Assert.IsNotNull( data );
      int recordSize;
      project.EntityPropertyLayout( out recordSize );
      int blockStart = (int)data.Length - 3 * recordSize;
      int stride;
      var alphaPointers = EntityPointers( data, 0, out stride );
      var bravoPointers = EntityPointers( data, 1, out stride );
      Assert.AreEqual( blockStart, alphaPointers[1].Value, "Rat" );
      Assert.AreEqual( blockStart + recordSize, alphaPointers[2].Value, "Guard" );
      Assert.AreEqual( blockStart + 2 * recordSize, bravoPointers[0].Value, "Unused, placed only on Bravo" );

      // Per-map files: Bravo's file holds only Unused's record.
      var files = ExportFiles( project );
      var bravoFile = files.First( f => f.Map == bravo );
      Assert.AreEqual( 1, bravoFile.Layout.EntityPropertyRecords.Count );
      Assert.AreEqual( TYPE_UNUSED, bravoFile.Layout.EntityPropertyRecords[0].Type.ID );
      Assert.AreEqual( (int)bravoFile.Data.Length - recordSize, bravoFile.Layout.EntityPropertiesOffset );
      Assert.AreEqual( 2, files.First( f => f.Map != bravo ).Layout.EntityPropertyRecords.Count );
    }



    [TestMethod]
    public void TestExportWithoutPropertiesWritesEmptyRecords()
    {
      var project = BuildProject();
      project.EntityProperties.Clear();
      AddAlpha( project );

      var file = ExportFiles( project )[0];
      int stride;
      var pointers = EntityPointers( file.Data, 0, out stride );
      Assert.AreEqual( 11, stride, "the record keeps its two pointer bytes" );
      Assert.AreEqual( (int)file.Data.Length, pointers[1].Value, "an empty record is the end of the file" );
      Assert.AreEqual( (int)file.Data.Length, pointers[2].Value );
      Assert.AreEqual( 0, pointers[0].Value );
      Assert.AreEqual( 0, file.Layout.EntityPropertyRecordSize );
      Assert.AreEqual( 2, file.Layout.EntityPropertyRecords.Count );

      string labels = Collapse( project.GenerateEntityLabelsAsm() );
      Assert.IsTrue( labels.Contains( ".const ENTITY_PROPS_SIZE = $00" ), labels );
      Assert.IsTrue( labels.Contains( "(no entity properties defined)" ), labels );
    }



    [TestMethod]
    public void TestExportStopsOnBadSymbolsAndOversizedRecords()
    {
      // No symbol.
      var project = BuildProject();
      AddAlpha( project );
      project.EntityProperties[1].ExportSymbol = "";
      List<string> errors;
      Assert.IsNull( project.ExportAsGameBinaryFiles( "MAP_%d.bin", "", true, true, true, out errors ) );
      Assert.AreEqual( 1, errors.Count, string.Join( "\n", errors ) );
      StringAssert.Contains( errors[0], "'Speed'" );
      StringAssert.Contains( errors[0], "no export symbol" );

      // Not a label.
      project.EntityProperties[1].ExportSymbol = "1ST";
      Assert.IsNull( project.ExportAsGameBinaryFiles( "MAP_%d.bin", "", true, true, true, out errors ) );
      Assert.AreEqual( 1, errors.Count, string.Join( "\n", errors ) );
      StringAssert.Contains( errors[0], "'1ST'" );
      StringAssert.Contains( errors[0], "not a valid label" );

      // Used twice.
      project.EntityProperties[1].ExportSymbol = "MAX_HEALTH";
      Assert.IsNull( project.ExportAsGameBinaryFiles( "MAP_%d.bin", "", true, true, true, out errors ) );
      Assert.AreEqual( 1, errors.Count, string.Join( "\n", errors ) );
      StringAssert.Contains( errors[0], "'Max health' and 'Speed'" );
      StringAssert.Contains( errors[0], "'MAX_HEALTH'" );

      // Clashes with an entity type's ENTITY_ label.
      project.EntityProperties[1].ExportSymbol = "SPEED";
      project.EntityTypes[0].ExportSymbol = "PROP_SPEED";
      Assert.IsNull( project.ExportAsGameBinaryFiles( "MAP_%d.bin", "", true, true, true, out errors ) );
      Assert.AreEqual( 1, errors.Count, string.Join( "\n", errors ) );
      StringAssert.Contains( errors[0], "ENTITY_PROP_SPEED" );
      project.EntityTypes[0].ExportSymbol = "RAT";

      // The direct one-map export reports the same, prefixed with the map.
      project.EntityProperties[1].ExportSymbol = "";
      Assert.IsNull( project.ExportMapAsGameBinary( project.Maps[0], true, true, true, out errors ) );
      Assert.AreEqual( 1, errors.Count );
      StringAssert.StartsWith( errors[0], "map 'Alpha': " );
      project.EntityProperties[1].ExportSymbol = "SPEED";

      // Over 256 bytes.
      for ( int i = 0; i < 127; ++i )
      {
        Property( project, "W" + i, MapProject.EntityPropertyKind.WORD, "W" + i );
      }
      int recordSize;
      project.EntityPropertyLayout( out recordSize );
      Assert.AreEqual( 258, recordSize );
      Assert.IsNull( project.ExportAsGameBinaryFiles( "MAP_%d.bin", "", true, true, true, out errors ) );
      Assert.AreEqual( 1, errors.Count, string.Join( "\n", errors ) );
      StringAssert.Contains( errors[0], "258 bytes" );
      StringAssert.Contains( errors[0], "256" );

      // Exactly 256 is fine.
      project.EntityProperties.RemoveAt( project.EntityProperties.Count - 1 );
      project.EntityPropertyLayout( out recordSize );
      Assert.AreEqual( 256, recordSize );
      Assert.IsNotNull( project.ExportAsGameBinaryFiles( "MAP_%d.bin", "", true, true, true, out errors ), string.Join( "\n", errors ) );
    }



    [TestMethod]
    public void TestAsmConstantsNameTheOffsetsAndMasks()
    {
      var project = BuildProject();

      string header = Collapse( MapProject.GenerateGameBinaryHeaderAsm() );
      Assert.IsTrue( header.Contains( ".const MAP_ENTITY_PROPS_LO = $09" ), header );
      Assert.IsTrue( header.Contains( ".const MAP_ENTITY_PROPS_HI = $0A" ), header );
      Assert.IsTrue( header.Contains( ".const MAP_ENTITY_SIZE = $0B" ), header );
      Assert.IsTrue( header.Contains( "(11 bytes per entity)" ), header );

      string labels = Collapse( project.GenerateEntityLabelsAsm() );
      Assert.IsTrue( labels.Contains( ".const ENTITY_GUARD = $02" ), labels );
      Assert.IsTrue( labels.Contains( ".const ENTITY_PROPS_SIZE = $04" ), labels );
      Assert.IsTrue( labels.Contains( ".const ENTITY_PROP_MAX_HEALTH = $00 // Max health (word)" ), labels );
      Assert.IsTrue( labels.Contains( ".const ENTITY_PROP_SPEED = $02 // Speed (byte)" ), labels );
      Assert.IsTrue( labels.Contains( ".const ENTITY_PROP_ONE_HIT_KILL = $03 // One hit kill (flag)" ), labels );
      Assert.IsTrue( labels.Contains( ".const ENTITY_PROP_ONE_HIT_KILL_MASK = %00000001" ), labels );
      Assert.IsTrue( labels.Contains( ".const ENTITY_PROP_SCOURGE_1 = $03" ), labels );
      Assert.IsTrue( labels.Contains( ".const ENTITY_PROP_SCOURGE_1_MASK = %00000010" ), labels );
      Assert.IsFalse( labels.Contains( "ENTITY_PROP_MAX_HEALTH_MASK" ), "numbers have no mask" );

      // A property the export would reject is a comment, never a broken label.
      project.EntityProperties[1].ExportSymbol = "1ST";
      labels = Collapse( project.GenerateEntityLabelsAsm() );
      Assert.IsFalse( labels.Contains( ".const ENTITY_PROP_1ST" ), labels );
      Assert.IsTrue( labels.Contains( "// SKIPPED 'Speed'" ), labels );
    }



    // ---------------------------------------------------------------- the Entities tab

    private static void WithEditor( MapProject Project, Action<MapEditor, StudioMapProject> Body )
    {
      StudioTestHost.RunOnSta( () =>
      {
        string path = Path.Combine( Path.GetTempPath(), "C64StudioEntityProps_" + Guid.NewGuid().ToString( "N" ) + ".mapproject" );
        File.WriteAllBytes( path, Project.SaveToBuffer().Data() );
        try
        {
          using ( var editor = new MapEditor( StudioTestHost.CreateCore() ) )
          {
            editor.DocumentInfo.DocumentFilename = path;
            Assert.IsTrue( editor.LoadDocument(), "the project loads" );
            CreateHandles( editor );
            Application.DoEvents();
            Body( editor, (StudioMapProject)Field( editor, "m_MapProject" ) );
          }
        }
        finally
        {
          foreach ( var file in new[] { path, Path.ChangeExtension( path, ".mapscratch" ), Path.ChangeExtension( path, ".mapoutlines" ) } )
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



    private static void CreateHandles( Control Control )
    {
      var handle = Control.Handle;
      foreach ( Control child in Control.Controls )
      {
        CreateHandles( child );
      }
    }



    private static object Field( object Owner, string Name )
    {
      var field = Owner.GetType().GetField( Name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public );
      Assert.IsNotNull( field, "MapEditor field '" + Name + "' not found" );
      return field.GetValue( Owner );
    }



    private static object Invoke( object Owner, string Name, params object[] Args )
    {
      var method = Owner.GetType().GetMethod( Name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public );
      Assert.IsNotNull( method, "MapEditor method '" + Name + "' not found" );
      return method.Invoke( Owner, Args );
    }



    /// <summary>The bag the grid shows (its SelectedObject), null when it shows nothing.</summary>
    private static EntityTypePropertyBag GridBag( MapEditor Editor )
    {
      var grid = Field( Editor, "propertyGridEntityType" );
      return grid.GetType().GetProperty( "SelectedObject" ).GetValue( grid, null ) as EntityTypePropertyBag;
    }



    private static void SelectTypeRow( MapEditor Editor, int Index )
    {
      var list = (ListView)Field( Editor, "listEntityTypes" );
      var handle = list.Handle;
      foreach ( ListViewItem item in list.Items )
      {
        item.Selected = ( item.Index == Index );
      }
      Application.DoEvents();
    }



    private static void SelectPropertyRow( MapEditor Editor, int Index )
    {
      var list = (ListView)Field( Editor, "listEntityProperties" );
      var handle = list.Handle;
      foreach ( ListViewItem item in list.Items )
      {
        item.Selected = ( item.Index == Index );
      }
      Application.DoEvents();
    }



    [TestMethod]
    public void TestEditorGridEditsTheSelectedTypeAndNavigationStaysClean()
    {
      var project = BuildProject();
      AddAlpha( project );

      WithEditor( project, ( editor, studioProject ) =>
      {
        var schemaList = (ListView)Field( editor, "listEntityProperties" );
        Assert.AreEqual( 4, schemaList.Items.Count, "the schema list shows every property" );
        Assert.AreEqual( "Max health", schemaList.Items[0].Text );
        Assert.AreEqual( "Word", schemaList.Items[0].SubItems[1].Text );
        Assert.AreEqual( "MAX_HEALTH", schemaList.Items[0].SubItems[2].Text );
        Assert.AreEqual( "$00", schemaList.Items[0].SubItems[3].Text );
        Assert.AreEqual( "", schemaList.Items[0].SubItems[4].Text );
        Assert.AreEqual( "$03", schemaList.Items[3].SubItems[3].Text );
        Assert.AreEqual( "%00000010", schemaList.Items[3].SubItems[4].Text );

        Assert.IsNull( GridBag( editor ), "no type selected, nothing in the grid" );
        Assert.IsFalse( editor.Modified );

        // Rows are in EntityTypes order: Rat, Guard, Unused.
        SelectTypeRow( editor, 1 );
        var bag = GridBag( editor );
        Assert.IsNotNull( bag, "the grid shows the selected type" );
        Assert.AreEqual( TYPE_GUARD, bag.Type.ID );
        var rows = bag.GetProperties();
        Assert.AreEqual( 4, rows.Count );
        Assert.AreEqual( "Max health", rows[0].DisplayName );
        Assert.AreEqual( "Hit points at spawn.", rows[0].Description );
        Assert.AreEqual( typeof( ushort ), rows[0].PropertyType );
        Assert.AreEqual( typeof( byte ), rows[1].PropertyType );
        Assert.AreEqual( typeof( bool ), rows[2].PropertyType );
        Assert.AreEqual( (ushort)300, rows[0].GetValue( bag ) );
        Assert.AreEqual( (byte)3, rows[1].GetValue( bag ) );
        Assert.AreEqual( true, rows[2].GetValue( bag ) );
        Assert.AreEqual( false, rows[3].GetValue( bag ) );
        Assert.IsTrue( rows[0].ShouldSerializeValue( bag ), "a value shows bold" );
        Assert.IsFalse( rows[3].ShouldSerializeValue( bag ), "the default does not" );
        Assert.IsFalse( editor.Modified, "selecting a type is navigation" );

        // Edits through the grid rows land on the type and mark the document.
        rows[0].SetValue( bag, (ushort)42 );
        rows[3].SetValue( bag, true );
        var guard = studioProject.EntityTypes.First( t => t.ID == TYPE_GUARD );
        Assert.AreEqual( 42, StudioMapProject.EntityPropertyValueOf( guard, studioProject.EntityProperties[0] ) );
        Assert.AreEqual( 1, StudioMapProject.EntityPropertyValueOf( guard, studioProject.EntityProperties[3] ) );
        Assert.IsTrue( editor.Modified );

        // The same value again changes nothing.
        editor.SetUnmodified();
        rows[0].SetValue( bag, (ushort)42 );
        Assert.IsFalse( editor.Modified, "writing the value a row already has is not an edit" );

        // Reset goes back to the default.
        rows[0].ResetValue( bag );
        Assert.AreEqual( 0, StudioMapProject.EntityPropertyValueOf( guard, studioProject.EntityProperties[0] ) );
        Assert.IsFalse( rows[0].ShouldSerializeValue( bag ) );
        Assert.IsTrue( editor.Modified );

        // Another type: its own values, no edit.
        editor.SetUnmodified();
        SelectTypeRow( editor, 0 );
        bag = GridBag( editor );
        Assert.AreEqual( TYPE_RAT, bag.Type.ID );
        Assert.AreEqual( (byte)1, bag.GetProperties()[1].GetValue( bag ) );
        Assert.AreEqual( true, bag.GetProperties()[3].GetValue( bag ) );
        SelectPropertyRow( editor, 2 );
        Assert.AreEqual( "One hit kill", ( (TextBox)Field( editor, "editEntityPropertyName" ) ).Text );
        Assert.AreEqual( "ONE_HIT_KILL", ( (TextBox)Field( editor, "editEntityPropertySymbol" ) ).Text );
        Assert.IsFalse( editor.Modified, "selecting rows never dirties the project" );
      } );
    }



    [TestMethod]
    public void TestEditorSchemaButtonsAddUpdateReorderAndDelete()
    {
      var project = BuildProject();
      project.EntityProperties.Clear();
      foreach ( var type in project.EntityTypes )
      {
        type.PropertyValues.Clear();
      }

      WithEditor( project, ( editor, studioProject ) =>
      {
        var schemaList  = (ListView)Field( editor, "listEntityProperties" );
        var editName    = (TextBox)Field( editor, "editEntityPropertyName" );
        var editSymbol  = (TextBox)Field( editor, "editEntityPropertySymbol" );
        var editHelp    = (TextBox)Field( editor, "editEntityPropertyDescription" );
        var comboKind   = Field( editor, "comboEntityPropertyKind" );
        var kindIndex   = comboKind.GetType().GetProperty( "SelectedIndex" );
        var btnUpdate   = (Control)Field( editor, "btnUpdateEntityProperty" );
        var btnDelete   = (Control)Field( editor, "btnDeleteEntityProperty" );
        var btnUp       = (Control)Field( editor, "btnEntityPropertyUp" );
        var btnDown     = (Control)Field( editor, "btnEntityPropertyDown" );
        Assert.AreEqual( 0, schemaList.Items.Count );
        Assert.IsFalse( btnUpdate.Enabled );
        Assert.IsFalse( btnDelete.Enabled );

        // Add: the symbol comes from the name when left empty.
        editName.Text   = "Max health";
        editSymbol.Text = "";
        editHelp.Text   = "Hit points at spawn.";
        kindIndex.SetValue( comboKind, 2, null );
        Invoke( editor, "btnAddEntityProperty_Click", new object[] { null } );
        Assert.AreEqual( 1, studioProject.EntityProperties.Count );
        var health = studioProject.EntityProperties[0];
        Assert.AreEqual( 0, health.ID );
        Assert.AreEqual( "Max health", health.Name );
        Assert.AreEqual( StudioMapProject.EntityPropertyKind.WORD, health.Kind );
        Assert.AreEqual( "MAX_HEALTH", health.ExportSymbol );
        Assert.AreEqual( "Hit points at spawn.", health.Description );
        Assert.IsTrue( editor.Modified );
        Assert.AreEqual( 1, schemaList.Items.Count );
        Assert.AreEqual( 1, schemaList.SelectedItems.Count, "the new row is selected" );
        Assert.IsTrue( btnUpdate.Enabled );
        Assert.IsTrue( btnDelete.Enabled );
        Assert.IsFalse( btnUp.Enabled, "one row: nowhere to move" );
        Assert.IsFalse( btnDown.Enabled );

        editName.Text   = "Fast";
        editSymbol.Text = "IS_FAST";
        editHelp.Text   = "";
        kindIndex.SetValue( comboKind, 0, null );
        Invoke( editor, "btnAddEntityProperty_Click", new object[] { null } );
        var fast = studioProject.EntityProperties[1];
        Assert.AreEqual( 1, fast.ID );
        Assert.AreEqual( StudioMapProject.EntityPropertyKind.BOOL, fast.Kind );
        Assert.AreEqual( "IS_FAST", fast.ExportSymbol );
        Assert.AreEqual( "$02", schemaList.Items[1].SubItems[3].Text, "a bool sits after the word" );
        Assert.AreEqual( "%00000001", schemaList.Items[1].SubItems[4].Text );
        Assert.IsTrue( btnUp.Enabled );
        Assert.IsFalse( btnDown.Enabled );

        // A type's value, then Update with a smaller kind clamps it.
        var guard = studioProject.EntityTypes.First( t => t.ID == TYPE_GUARD );
        StudioMapProject.SetEntityPropertyValue( guard, health, 300 );
        SelectPropertyRow( editor, 0 );
        Assert.AreEqual( "Max health", editName.Text );
        Assert.AreEqual( 2, (int)kindIndex.GetValue( comboKind, null ) );
        editName.Text = "Health";
        kindIndex.SetValue( comboKind, 1, null );
        editor.SetUnmodified();
        Invoke( editor, "btnUpdateEntityProperty_Click", new object[] { null } );
        Assert.AreEqual( "Health", health.Name );
        Assert.AreEqual( StudioMapProject.EntityPropertyKind.BYTE, health.Kind );
        Assert.AreEqual( 255, StudioMapProject.EntityPropertyValueOf( guard, health ), "clamped to the new kind" );
        Assert.AreEqual( "Health", schemaList.Items[0].Text );
        Assert.AreEqual( "Byte", schemaList.Items[0].SubItems[1].Text );
        Assert.AreEqual( "$01", schemaList.Items[1].SubItems[3].Text, "the flag byte moved with the smaller number" );
        Assert.IsTrue( editor.Modified );

        // Down moves Health below Fast; the export order follows the list.
        editor.SetUnmodified();
        Invoke( editor, "btnEntityPropertyDown_Click", new object[] { null } );
        Assert.AreSame( fast, studioProject.EntityProperties[0] );
        Assert.AreSame( health, studioProject.EntityProperties[1] );
        Assert.AreEqual( "Fast", schemaList.Items[0].Text );
        Assert.AreEqual( 1, schemaList.SelectedItems.Count );
        Assert.AreEqual( "Health", schemaList.SelectedItems[0].Text, "the moved row stays selected" );
        Assert.IsTrue( editor.Modified );
        Invoke( editor, "btnEntityPropertyUp_Click", new object[] { null } );
        Assert.AreSame( health, studioProject.EntityProperties[0] );

        // Delete (no type has a value for Fast, so no question): the values of the others stay.
        SelectPropertyRow( editor, 1 );
        editor.SetUnmodified();
        Invoke( editor, "btnDeleteEntityProperty_Click", new object[] { null } );
        Assert.AreEqual( 1, studioProject.EntityProperties.Count );
        Assert.AreSame( health, studioProject.EntityProperties[0] );
        Assert.AreEqual( 1, schemaList.Items.Count );
        Assert.AreEqual( 255, StudioMapProject.EntityPropertyValueOf( guard, health ) );
        Assert.IsTrue( editor.Modified );

        // Deleting a property with values drops them (the handler asks first; this is what it then does).
        Invoke( editor, "DeleteEntityProperty", health );
        Assert.AreEqual( 0, studioProject.EntityProperties.Count );
        Assert.AreEqual( 0, guard.PropertyValues.Count, "its values went with it" );
        Assert.AreEqual( 0, schemaList.Items.Count );

        // The grid of a selected type follows the schema.
        SelectTypeRow( editor, 1 );
        Assert.AreEqual( 0, GridBag( editor ).GetProperties().Count );
        editName.Text   = "Group";
        editSymbol.Text = "GROUP";
        kindIndex.SetValue( comboKind, 1, null );
        Invoke( editor, "btnAddEntityProperty_Click", new object[] { null } );
        Assert.AreEqual( 1, GridBag( editor ).GetProperties().Count, "a new property is a new grid row" );
        Assert.AreEqual( "Group", GridBag( editor ).GetProperties()[0].DisplayName );
      } );
    }
  }
}
