using GR.Collections;
using RetroDevStudio;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;



namespace RetroDevStudio.Formats
{
  public class MapProject
  {
    public class TileChar
    {
      public byte       Character = 0;
      public byte       Color = 1;
    };

    /// <summary>
    /// Map outline (paint mode) tool settings — persisted per PROJECT so
    /// brush/eraser/border sizes, stamp scale, text font, ink/fill colors
    /// and the extend step survive reopening. Defaults here must match
    /// the editor's Designer defaults (a missing chunk falls back to
    /// these). Colors are raw ARGB so full alpha survives.
    /// </summary>
    /// <summary>Action a pen barrel button can be bound to (see OutlineToolSettings.PenButtonBindings).</summary>
    public enum OutlinePenButtonAction
    {
      None = 0,
      Eyedropper,
      ToggleEraser,
      Brush,
      Selection,
      Undo,
      Redo,
      CenterView,
      ResetZoom
    }

    public class MapOutlineToolSettings
    {
      public int        BrushSize = 8;
      public int        EraserSize = 24;
      public int        ShapeBorderSize = 3;
      public int        StampScale = 1;
      public string     TextFontFamily = "Arial";
      public int        TextFontSize = 16;
      public bool       TextFontBold = false;
      public bool       TextFontItalic = false;
      public uint       InkColorARGB = 0xFFFFFFFF;
      public uint       FillColorARGB = 0xFF808080;
      public int        ExtendStep = 32;
      public List<uint> RecentColorsARGB = new List<uint>();
      // ---- Pen (Wacom) settings. All persisted; defaults match the canvas. ----
      public bool       PenPressureEnabled = true;
      public int        PenPressureTarget = 2;        // 0 = size, 1 = opacity, 2 = both
      public float      PenPressureGamma = 1.0f;
      public float      PenMinWidth = 1.0f;
      public float      PenMinAlpha = 0.2f;
      public bool       PenFlipEraser = true;
      public int        PenCursorIndex = 0;
      // Per barrel button (index 0 = lower, 1 = upper) → OutlinePenButtonAction id.
      // Default None: the pen must not change the ink colour or the selected tool
      // as a side effect — the user opts each button in from the sidebar.
      public List<int>  PenButtonBindings = new List<int>()
        { (int)OutlinePenButtonAction.None, (int)OutlinePenButtonAction.None };
      // Text object spacing defaults (extra px between characters / lines).
      public float      TextCharSpacing = 0f;
      public float      TextLineSpacing = 0f;
      // Layout grid overlay: lattice anchored at the image's TOP-LEFT
      // (auto-realigns on canvas extend — the origin IS the anchor). Text
      // objects optionally snap their anchor to it on drag-moves only.
      public bool       GridVisible = false;
      public int        GridSize = 32;
      public bool       SnapTextToGrid = false;
    };

    public class Marker
    {
      public int        X = 0;
      public int        Y = 0;
      public int        Type = 0;
      public string     Name = "";
      public byte       Value1 = 0;
      public byte       Value2 = 0;
      // Third per-marker value (editor toolbar "3:" field). Defaults to 0 for
      // new markers and for old files that predate this field. Exported as the
      // LAST byte of the marker record (offset $09) so the existing record
      // offsets (tag..link_id) stay unchanged for backward compatibility.
      public byte       Value3 = 0;
      // Fourth per-marker value (editor toolbar "4:" field). Same contract as
      // Value3: defaults to 0, exported appended after Value3 (offset $0A) so the
      // earlier record offsets stay unchanged for backward compatibility.
      public byte       Value4 = 0;
      public bool       Enabled = true;
      public bool       Triggered = false;
      // When set, the game runtime disables every marker that shares this
      // marker's GroupId (clears their Enabled bits) the moment THIS marker
      // fires — one trigger shuts down its whole group. Default false =
      // nothing is auto-disabled and the marker can keep firing.
      // Exported as bit 2 of the marker FLAGS byte alongside Enabled (bit 0)
      // and Triggered (bit 1); the runtime pairs it with GroupId (offset $06).
      public bool       AutoDisableGroupAfterTrigger = false;
      // Per-marker group identifier. Lets the game runtime
      // enable/disable batches of markers at once (e.g. "all triggers
      // for room 5" → GroupId == 5). Default 0 = no group / global.
      // Persisted as a single byte in both the chunk format and the
      // game-binary export record.
      public byte       GroupId = 0;
      // Trigger-chain link fields. Markers can act as triggers that
      // queue one another: LinkToID points at the marker this one
      // hands off to; LinkID is this marker's own identifier within
      // the chain. Both default 0 (= no link). Persisted as the last
      // two bytes of the chunk format and the game-binary record.
      public byte       LinkToID = 0;
      public byte       LinkID = 0;
      // Footprint in characters. A marker covers a Width x Height block of
      // cells anchored at its top-left (X,Y); both default to 1. Editor and
      // project-file only — the game-binary export fans the marker out into
      // one 1x1 record per occupied cell instead of storing Width/Height.
      public int        Width = 1;
      public int        Height = 1;
      // Which editor tile layer this marker belongs to (0 = Background).
      // DISPLAY AND SELECTION ONLY: hiding the layer hides the marker and
      // makes it unclickable, but the export writes every marker of the map
      // regardless of its layer. Persisted as the last I32 of the
      // MAP_MARKERS chunk; clamped into the map's layer range on load.
      public int        LayerIndex = 0;
    };

    public class MarkerType
    {
      public string     Name = "";
      public string     ExportSymbol = "";
      public int        Color = 1;
      public int        ID = 0;
      public int        TagID = 0;
      // Editor-only free-form description of what this marker type
      // represents. Persisted in the map project file but never written
      // to the game binary or any sidecar.
      public string     Description = "";
    };

    public class Entity
    {
      public int        X = 0;
      public int        Y = 0;
      public int        Type = 0;
      public byte       Value1 = 0;
      public byte       Value2 = 0;
      public bool       Enabled = true;
      public bool       Triggered = false;
      // Which editor tile layer this entity belongs to (0 = Background).
      // Same contract as Marker.LayerIndex: display and selection only, the
      // export writes every entity of the map. Persisted as the last I32 of
      // the MAP_ENTITIES chunk; clamped into the map's layer range on load.
      public int        LayerIndex = 0;
    };

    public class EntityType
    {
      public string     Name = "";
      public string     ExportSymbol = "";
      public int        ID = 0;
      public int        TagID = 0;
      /// <summary>
      /// Editor-only: the charset the Entities tab shows (and edits) this
      /// type's tile for. Persisted, NEVER exported. The tile itself is kept
      /// per charset (MapCharset.EntityTiles): a map draws and exports the
      /// type with the tile of its OWN charset.
      /// </summary>
      public int        PreviewCharsetIndex = 0;
      /// <summary>
      /// This type's archetype property values by EntityProperty.ID (a BOOL
      /// as 0/1). No entry = the default 0 / false, which is also how
      /// SetEntityPropertyValue stores a 0. Saved after the type's other
      /// fields in its MAP_ENTITY_TYPES chunk; values of properties the
      /// project no longer has are dropped on load and on delete.
      /// </summary>
      public Dictionary<int, int> PropertyValues = new Dictionary<int, int>();
    };

    /// <summary>Value kinds of an archetype property; the numbers are the saved codes.</summary>
    public enum EntityPropertyKind
    {
      BOOL = 0,
      BYTE = 1,
      WORD = 2
    };

    /// <summary>
    /// One archetype property every entity type has a value of (see
    /// EntityProperties). The per-type value lives in
    /// EntityType.PropertyValues under this property's ID. The game-binary
    /// export writes each type's values as one record (EntityPropertyLayout:
    /// numeric properties first, then the BOOLs as bits) and the entity-labels
    /// sidecar names the property's byte offset, ENTITY_PROP_&lt;ExportSymbol&gt;,
    /// plus ENTITY_PROP_&lt;ExportSymbol&gt;_MASK for a BOOL.
    /// </summary>
    public class EntityProperty
    {
      public int                ID = 0;
      public string             Name = "";
      public EntityPropertyKind Kind = EntityPropertyKind.BYTE;
      public string             ExportSymbol = "";
      /// <summary>Editor-only help text (the property grid's help pane).</summary>
      public string             Description = "";
    };

    /// <summary>
    /// Where one entity type is placed within one charset (see
    /// EntityUsageByCharset): the maps bound to that charset that hold its
    /// entities, and how many there are on them together.
    /// </summary>
    public class EntityCharsetUsage
    {
      public EntityType Type = null;
      public int        CharsetIndex = 0;
      public List<Map>  Maps = new List<Map>();
      public int        Count = 0;
    };

    /// <summary>
    /// Runtime control-byte values for <see cref="MapStringLine.Terminator"/>
    /// and the asm exporter. Values match Dreadhold's map-string runtime
    /// (see Z:\DevC64\Dreadhold\src\map_strings.asm:11-17). Color bytes are
    /// $00..$0F (the 16 C64 palette indices) and bytes $20..$F9 are
    /// screen-code character data — neither needs a constant here.
    /// </summary>
    public const byte MAP_STRING_END_OF_TEXT     = 0xFF;
    public const byte MAP_STRING_END_OF_LINE     = 0xFD;
    public const byte MAP_STRING_PRESS_FIRE      = 0xFC;
    public const byte MAP_STRING_CLEAR_TEXT_AREA = 0xFB;
    public const byte MAP_STRING_SHOW_NEXT_PAGE_MARKER = 0xFA;

    /// <summary>
    /// Sentinel for "this line has no control byte — skip emission". $FF
    /// is END_OF_TEXT; using it as a sentinel is unambiguous because the
    /// renderer only ever reads it as the message-stream terminator, never
    /// as a per-line color byte.
    /// </summary>
    public const byte MAP_STRING_NO_CONTROL_CODE = 0xFF;
    /// <summary>
    /// Sentinel for "this line has no terminator — skip emission". $00
    /// is COLOR_BLACK in the byte-stream alphabet; using it as a sentinel
    /// for the terminator field is unambiguous because terminators are
    /// only ever $FC (PRESS_FIRE), $FD (END_OF_LINE) or $FA
    /// (SHOW_NEXT_PAGE_MARKER) in the stream.
    /// </summary>
    public const byte MAP_STRING_NO_TERMINATOR   = 0x00;

    /// <summary>
    /// One of up to 5 lines in a <see cref="MapString"/>.
    ///
    /// <see cref="ControlCode"/> is the line's leading control byte. The
    /// runtime's line-start scan (game_message.asm READ_STRING_BYTE) reads
    /// bytes <c>&lt; $20</c> as the line color, so $00..$0F set the line's
    /// foreground colour and $10..$1F are reserved for future runtime
    /// extensions. The byte is only emitted at export time when
    /// <see cref="Text"/> is non-empty (matches the Dreadhold convention
    /// where blank middle lines emit just END_OF_LINE).
    ///
    /// <see cref="Text"/> is plain authored text — no inline tokens.
    /// Every char becomes one screen code via the per-project lowercase /
    /// uppercase / numbers offsets, plus the fixed C64 punctuation map.
    ///
    /// <see cref="Terminator"/> is the control byte that ends the line:
    /// END_OF_LINE for a normal break, PRESS_FIRE to render the static
    /// "Press Fire to continue" prompt and block until fire, or
    /// SHOW_NEXT_PAGE_MARKER to show the runtime's "more text" marker.
    /// </summary>
    /// <summary>Per-line text justification within the runtime text area.</summary>
    public const byte MAP_STRING_JUSTIFY_LEFT   = 0;
    public const byte MAP_STRING_JUSTIFY_CENTER = 1;
    public const byte MAP_STRING_JUSTIFY_RIGHT  = 2;

    public class MapStringLine
    {
      // Default to "None" sentinels so a freshly-added MapString emits
      // nothing for lines the user hasn't filled in. Existing project
      // files keep whatever value was saved (white control code by
      // default for pre-sentinel projects, $FD for terminator, etc).
      public byte   ControlCode   = MAP_STRING_NO_CONTROL_CODE;
      public string Text          = "";
      public byte   Terminator    = MAP_STRING_NO_TERMINATOR;
      // Editor-side hint applied at export time only: pads <see cref="Text"/>
      // with leading spaces so it lands left-aligned (no padding), centered,
      // or right-aligned within MapStringsTextAreaWidth columns. Not stored
      // as a stream byte — the runtime sees the already-padded characters.
      public byte   Justification = MAP_STRING_JUSTIFY_LEFT;
    };

    /// <summary>
    /// One named, exportable game-message script. Up to 5 lines of text
    /// rendered into the C64 game's UI text area. <see cref="Label"/>
    /// is the user-supplied asm identifier (e.g. <c>TEXT_HIT</c>) used to
    /// emit a <c>.const &lt;Label&gt; = &lt;index&gt;</c> in the sidecar; must be a
    /// valid asm identifier to be included on export. <see cref="Lines"/> is
    /// always 5 slots — empty trailing slots are dropped at export time. When
    /// <see cref="ClearTextAreaAtEnd"/> is true, a CLEAR_TEXT_AREA byte is
    /// emitted right before the mandatory END_OF_TEXT terminator.
    /// </summary>
    public class MapString
    {
      public string          Label              = "";
      public MapStringLine[] Lines              = new MapStringLine[5]
      {
        new MapStringLine(), new MapStringLine(), new MapStringLine(), new MapStringLine(), new MapStringLine()
      };
      public bool            ClearTextAreaAtEnd = false;
      // Per-string numeric identifier (0..255, default 0). Editor metadata
      // exported as the parallel MAP_STRING_ID byte table in the game
      // binary so runtime code can map an ID back to the string's index.
      // Not part of the rendered byte stream. Persisted as the last byte
      // of the MAP_STRING chunk.
      public byte            StringID           = 0;
    };

    /// <summary>
    /// One user-authored text export of the project (the "Custom Exports"
    /// tab): a template in Content, rendered against the exported data at the
    /// end of the game-binary export and written to Directory/FileName when
    /// Active. ID is the definition's identity - the Name is free to change.
    /// Directory: "" = the map export folder, relative = from the project
    /// file's folder, rooted = as is. Description and Content hold CRLF line
    /// endings (normalized on load). Persisted as MAP_CUSTOM_EXPORT.
    /// </summary>
    public class CustomExport
    {
      public int             ID                 = 0;
      public string          Name               = "";
      public bool            Active             = true;
      public string          Directory          = "";
      public string          FileName           = "";
      public string          Description        = "";
      public string          Content            = "";
    };

    public class Tile
    {
      public GR.Game.Layer<TileChar> Chars = new GR.Game.Layer<TileChar>();
      public string       Name = "";
      public int          Index = 0;
      public bool         Passable = true;
      public bool         NotExportedOnMap = false;
      public int          GroupId = 0;

      public Tile()
      {
        Chars.InvalidTile = new TileChar();
      }
    };

    /// <summary>
    /// One character set of the project together with the TILE LIBRARY built
    /// on it. A map picks a charset by index (Map.CharsetIndex) and its cell
    /// values are positions in THAT charset's Tiles list. Index 0 always
    /// exists: files from before multiple charsets load into it, and it keeps
    /// living in the legacy MAP_CHARSET / MAP_TILE chunks so older builds
    /// still open the file (they simply never see charsets >= 1).
    /// </summary>
    public class MapCharset
    {
      public CharsetProject   Charset = new CharsetProject();
      public List<Tile>       Tiles = new List<Tile>();
      /// <summary>Editor-only label; "" = the editor shows "Charset N".</summary>
      public string           DisplayName = "";
      /// <summary>
      /// The "Exported filename" of a STANDALONE charset: the game-binary and
      /// assembly exports write the charset under this name (".bin" appended
      /// when it has no extension, see StandaloneCharsetFileName). Ignored for
      /// a map charset, which ships only as its maps' numbered charset files.
      /// </summary>
      public string           ExportName = "";
      /// <summary>
      /// "Export character set": for a standalone charset, whether its file is
      /// written at all (checked without an ExportName is an export error).
      /// Map charsets ignore it in the per-map export; the all-maps binary
      /// (ExportedCharsets / ExportCharsetIndex) still compacts by it.
      /// </summary>
      public bool             ExportEnabled = true;
      /// <summary>
      /// A standalone charset belongs to the UI / menus, not to maps: no map
      /// can be bound to it (the editor hides it from the Map tab, the loader
      /// drops the flag when a file binds a map to it anyway) and the exports
      /// write it under its own ExportName. Charset 0 is never standalone.
      /// </summary>
      public bool             Standalone = false;
      // Tile-NAME settings that used to be project-wide: tile names are per
      // tile library now, so the settings follow the library. Stored by name
      // (not index) because tile indices shift when the list is rearranged.
      /// <summary>Tile dropped by a right-click on the map; "" = default behavior.</summary>
      public string           RightClickAction = "";
      /// <summary>Tile dropped by shift+left-click; "" = the editor falls back to tile 0.</summary>
      public string           ShiftClickBlankTile = "";
      /// <summary>
      /// Each entity type's tile in THIS charset's tile library, keyed by
      /// EntityType.ID; a type without an entry has no tile here. Kept with
      /// the charset so duplicating, removing and restoring a charset carry
      /// its entity tiles along, and tile edits in one library only ever
      /// renumber its own entries.
      /// </summary>
      public Dictionary<int, int> EntityTiles = new Dictionary<int, int>();

      public MapCharset()
      {
        SeedDefaultCharacters( Charset );
      }

      /// <summary>
      /// The C64 upper-case ROM font with CustomColor 1 — what every fresh
      /// charset starts from (this used to live in the MapProject ctor).
      /// </summary>
      public static void SeedDefaultCharacters( CharsetProject Charset )
      {
        for ( int i = 0; i < 256; ++i )
        {
          for ( int j = 0; j < 8; ++j )
          {
            Charset.Characters[i].Tile.CustomColor = 1;
            Charset.Characters[i].Tile.Data.SetU8At( j, ConstantData.UpperCaseCharsetC64.ByteAt( i * 8 + j ) );
          }
        }
      }

      /// <summary>
      /// Sets this charset's text mode and re-derives what every character
      /// keeps per mode (its graphic tile mode from mode + custom color, its
      /// bitmap size) - the model side of the character editor's mode combo,
      /// for the paths without an editor (load migration, a new charset, the
      /// imports). Images are not rebuilt here; the editor renders on display.
      /// </summary>
      public void SetMode( TextCharMode Mode )
      {
        Charset.Mode = Mode;
        uint numBytes = (uint)Lookup.NumBytesOfSingleCharacterBitmap( Mode );
        foreach ( var character in Charset.Characters )
        {
          character.Tile.Mode = Lookup.GraphicTileModeFromTextCharMode( Mode, character.Tile.CustomColor );
          if ( character.Tile.Data.Length != numBytes )
          {
            character.Tile.Data.Resize( numBytes );
          }
        }
      }

      /// <summary>Rebuilds the cached Tile.Index positions (never persisted).</summary>
      public void ReindexTiles()
      {
        for ( int i = 0; i < Tiles.Count; ++i )
        {
          Tiles[i].Index = i;
        }
      }

      /// <summary>The type's tile in this charset, -1 = none.</summary>
      public int EntityTileOf( EntityType Type )
      {
        int tile;
        if ( ( Type != null )
        &&   ( EntityTiles.TryGetValue( Type.ID, out tile ) ) )
        {
          return tile;
        }
        return -1;
      }

      /// <summary>Sets the type's tile in this charset; a negative index removes it (none).</summary>
      public void SetEntityTile( EntityType Type, int TileIndex )
      {
        if ( Type == null )
        {
          return;
        }
        if ( TileIndex < 0 )
        {
          EntityTiles.Remove( Type.ID );
        }
        else
        {
          EntityTiles[Type.ID] = TileIndex;
        }
      }

      // ---- Keeping entity tiles on the same picture while the library changes.
      // Same rules as the map-cell sweeps of the editor's tile mutators.

      /// <summary>A tile was inserted at Index: entries at or above it move up by one.</summary>
      public void ShiftEntityTilesForInsert( int Index )
      {
        RemapEntityTiles( tile => ( tile >= Index ) ? tile + 1 : tile );
      }

      /// <summary>
      /// The tile at Index was removed: an entry on it loses its tile (better
      /// an invisible entity than one silently showing whatever moved into
      /// the freed slot), entries above it move down by one.
      /// </summary>
      public void ShiftEntityTilesForRemoval( int Index )
      {
        RemapEntityTiles( tile => ( tile == Index ) ? -1 : ( ( tile > Index ) ? tile - 1 : tile ) );
      }

      /// <summary>The tile at From moved to To (list remove + insert).</summary>
      public void MoveEntityTiles( int From, int To )
      {
        RemapEntityTiles( tile =>
        {
          if ( tile == From )
          {
            return To;
          }
          if ( ( From < To )
          &&   ( tile > From )
          &&   ( tile <= To ) )
          {
            return tile - 1;
          }
          if ( ( From > To )
          &&   ( tile >= To )
          &&   ( tile < From ) )
          {
            return tile + 1;
          }
          return tile;
        } );
      }

      /// <summary>Tiles A and B swapped places.</summary>
      public void SwapEntityTiles( int A, int B )
      {
        RemapEntityTiles( tile => ( tile == A ) ? B : ( ( tile == B ) ? A : tile ) );
      }

      /// <summary>
      /// The library was permuted (OldToNew[old] = new). Entries outside the
      /// permutation (numbers past the library's end) stay as they are.
      /// </summary>
      public void PermuteEntityTiles( int[] OldToNew )
      {
        if ( OldToNew == null )
        {
          return;
        }
        RemapEntityTiles( tile => ( ( tile >= 0 ) && ( tile < OldToNew.Length ) ) ? OldToNew[tile] : tile );
      }

      private void RemapEntityTiles( Func<int, int> Remap )
      {
        var typeIds = new List<int>( EntityTiles.Keys );
        foreach ( int typeId in typeIds )
        {
          int mapped = Remap( EntityTiles[typeId] );
          if ( mapped < 0 )
          {
            EntityTiles.Remove( typeId );
          }
          else
          {
            EntityTiles[typeId] = mapped;
          }
        }
      }

      /// <summary>
      /// Deep copy. The art/palette/playground round-trips through the
      /// charset's own serializer and the tiles through the MAP_TILE chunk
      /// helpers — robust by construction, like CloneMap.
      /// </summary>
      public MapCharset Clone()
      {
        var copy = new MapCharset();
        copy.Charset.ReadFromBuffer( Charset.SaveToBuffer() );
        foreach ( var tile in Tiles )
        {
          copy.Tiles.Add( CloneTile( tile ) );
        }
        copy.ReindexTiles();
        copy.DisplayName         = DisplayName;
        copy.ExportName          = ExportName;
        copy.ExportEnabled       = ExportEnabled;
        copy.Standalone          = Standalone;
        copy.RightClickAction    = RightClickAction;
        copy.ShiftClickBlankTile = ShiftClickBlankTile;
        copy.EntityTiles         = new Dictionary<int, int>( EntityTiles );
        return copy;
      }

      /// <summary>Same mechanics as CloneMap: serialize the tile, read it back.</summary>
      public static Tile CloneTile( Tile Source )
      {
        var chunk = new GR.IO.FileChunk();
        if ( !chunk.ReadFromStream( new GR.IO.MemoryReader( BuildTileChunk( Source ).ToBuffer() ) ) )
        {
          return new Tile();
        }
        var tile = ReadTileChunk( chunk.MemoryReader() );
        tile.Index = Source.Index;
        return tile;
      }
    };

    /// <summary>
    /// Read-only snapshot of a <see cref="Map"/> taken at a point in time.
    /// Stored in <see cref="Map.Revisions"/>; the editor lets the user view
    /// any past revision (in read-only mode), revert the live map to one,
    /// or delete revisions they no longer want. Revisions persist in the
    /// project file but are deliberately excluded from any "export to game
    /// binary / asm" path — only the live map ships.
    ///
    /// The snapshot itself is just a <see cref="Map"/> instance whose
    /// <see cref="Map.Revisions"/> list is empty; nesting revisions inside
    /// snapshots would produce an unbounded chain on save.
    /// </summary>
    public class MapRevision
    {
      public string   Name = "";
      public DateTime CreatedAt = DateTime.Now;
      public Map      Snapshot = null;
    };

    /// <summary>
    /// One editor-only tile layer. Layers flatten on export (the topmost layer
    /// with a tile at a cell wins). All layers of a map share the map's single
    /// Width/Height and TileSpacingX/Y. Per the design: COLOUR overrides are
    /// per-layer (here); PASSABILITY (CharBlockedOverrides) is whole-map and
    /// lives on Map, not here.
    /// </summary>
    public class MapLayer
    {
      // Tile-grid (Width×Height). On upper layers, -1 = empty/transparent
      // (shows the layer below); the Background layer keeps the historical
      // semantics (0 is a real tile).
      public GR.Game.Layer<int>  Tiles              = new GR.Game.Layer<int>();
      // Per-character colour override (charW×charH); -1 = no override.
      public GR.Game.Layer<int>  TileColorOverrides = new GR.Game.Layer<int>();
      public string              Name    = "";
      public bool                Visible = true;
    }

    public class Map
    {
      // Editor-only tile layers. Layers[0] is the Background and holds all
      // pre-layer map content; higher indices render on top and flatten on
      // export. Tiles / TileColorOverrides below are PROXIES onto Layers[0] so
      // the large body of code that reads the background grid (dimensions,
      // export, undo, tests) keeps working unchanged. CharBlockedOverrides
      // stays whole-map (a real field, further below).
      public List<MapLayer>     Layers = new List<MapLayer>() { new MapLayer() { Name = "Background" } };

      // Editor-only: which layer is the active (selected) drawing layer for this
      // map. Persisted so reopening lands on the same layer. Per-layer visibility
      // lives on MapLayer.Visible.
      public int                SelectedLayerIndex = 0;

      // Background-layer tile grid — proxy to Layers[0].Tiles.
      public GR.Game.Layer<int> Tiles
      {
        get { return Layers[0].Tiles; }
        set { Layers[0].Tiles = value; }
      }
      /// <summary>
      /// Per-CHARACTER C64 color override applied at placement time. -1
      /// means "no override" — that character renders and exports using
      /// the tile's own per-character color. 0..15 means "paint that
      /// single character in this C64 color" for both the editor preview
      /// and the exported color grid; the underlying tile definition is
      /// unchanged.
      ///
      /// Dimensions: <see cref="Tiles"/>.Width × <see cref="TileSpacingX"/>
      /// by Tiles.Height × <see cref="TileSpacingY"/> — i.e. one slot per
      /// character cell on the map. A normal tile placement stamps the
      /// placement override (when not "Default") into every char cell of
      /// the tile's footprint, so visually the whole tile gets the colour.
      /// Ctrl+left-click writes a single char cell instead.
      ///
      /// File-format migration: older project files saved this layer at
      /// tile-grid dimensions (one value per tile). The load path detects
      /// that shape and replicates each tile-cell value across its
      /// spacing block to upgrade in-place — old projects look identical
      /// after the upgrade.
      /// </summary>
      public GR.Game.Layer<int> TileColorOverrides
      {
        get { return Layers[0].TileColorOverrides; }
        set { Layers[0].TileColorOverrides = value; }
      }

      /// <summary>
      /// Per-character one-way "blocked" override. true at a char =>
      /// that char is impassable in the exported passable bitfield,
      /// regardless of the placed tile's <see cref="Tile.Passable"/>.
      /// false (the default) defers to the tile.
      ///
      /// One-way: this layer can ONLY make tile-passable chars
      /// impassable (place per-character walls/obstacles over a passable
      /// floor tile). It cannot flip a tile-impassable char to passable
      /// — that direction would require a tri-state model and the user
      /// explicitly asked for block-only.
      ///
      /// Dimensions: <see cref="Tiles"/>.Width × <see cref="TileSpacingX"/>
      /// by Tiles.Height × <see cref="TileSpacingY"/> — one slot per
      /// character, mirroring <see cref="TileColorOverrides"/> exactly.
      /// Default <c>false</c> after a fresh <see cref="GR.Game.Layer{T}.Resize"/>
      /// (zero-init) IS the no-override sentinel — no separate reset
      /// step is needed.
      /// </summary>
      public GR.Game.Layer<bool> CharBlockedOverrides = new GR.Game.Layer<bool>();
      public string             Name = "";
      public int                TileSpacingX = 2;
      public int                TileSpacingY = 2;
      public List<Marker>       Markers = new List<Marker>();
      public List<Entity>       Entities = new List<Entity>();
      public GR.Memory.ByteBuffer   ExtraDataOld = new GR.Memory.ByteBuffer();
      public string             ExtraDataText = "";
      public int                AlternativeMultiColor1 = -1;
      public int                AlternativeMultiColor2 = -1;
      public int                AlternativeBackgroundColor = -1;
      public int                AlternativeBGColor4 = -1;
      public int                SelectedMarkerType = 0;
      public int                SelectedEntityType = -1;
      public int                MarkerDimOpacity = 100;

      // Per-map sequential allocator for marker GroupId. The "Find next"
      // button on the marker toolbar dispenses this value, then bumps it.
      // Starts at 1 (GroupId 0 is reserved for "no group"). Stored as int
      // so the cursor can sit at 256 to mean "exhausted" — Find next
      // refuses with a warning at that point because GroupId is a byte
      // in the exported map binary.
      public int                NextMarkerGroupId = 1;

      /// <summary>
      /// Stable identity for per-map auxiliary data stored OUTSIDE the
      /// project file (the .mapoutlines sidecar keys its images by this).
      /// Editor-side only: MapID is the number the game sees, and the user
      /// can change it, so the sidecars key by this GUID instead. Empty
      /// string = not assigned yet; assigned lazily on first use and
      /// persisted thereafter.
      /// Duplicating a map MUST assign a fresh GUID (CloneMap round-trips
      /// the serializer and would copy it).
      /// </summary>
      public string             OutlineGuid = "";

      /// <summary>
      /// Free-form per-map notes (the sidebar "Map memo"), stored as RTF
      /// so bold/italic/fonts survive. Empty = no memo (chunk skipped).
      /// </summary>
      public string             MemoRTF = "";

      /// <summary>
      /// When true this map is SKIPPED by every all-maps export (game
      /// binary, assembly, raw buffer). The per-map game-binary files are
      /// named by MapID, so the other maps keep their numbers. In the
      /// positional exports (the single-file game binary, assembly, raw
      /// buffer) the exported map count shrinks and later maps shift down -
      /// those have no placeholder slots; StartMapIndex is remapped at
      /// export time. Editing and explicit single-map exports are
      /// unaffected.
      /// </summary>
      public bool               NotExported = false;

      /// <summary>
      /// The map's number in the game: the number in its per-map export
      /// file names (MAP_%d.bin gives MAP_0005.bin), its MAP_ID_* constant,
      /// and what door markers store to name their target. Deleting, moving
      /// or excluding OTHER maps never changes it. 0..255, editable on the
      /// Map tab; -1 = not assigned yet: a map entering the project gets the
      /// lowest free ID from 1 (FindFreeMapID), and files saved before map
      /// IDs existed migrate on load (AssignMissingMapIDs). Two maps may
      /// share an ID while the user renumbers - the export refuses that.
      /// Persisted as an I32 appended to MAP_INFO; rides revisions, scratch
      /// blobs and CloneMap (a duplicated map must get a fresh one).
      /// </summary>
      public int                MapID = -1;

      /// <summary>
      /// Index into MapProject.Charsets of the character set (and tile
      /// library) this map is painted with. Tile indices in the layers are
      /// positions in THAT charset's tile list. Switching a map to another
      /// charset keeps the indices; cells beyond the new charset's tile count
      /// render as empty and export as the empty tile. Persisted as one byte
      /// appended to MAP_INFO; rides revisions, scratch blobs and CloneMap.
      /// </summary>
      public int                CharsetIndex = 0;

      /// <summary>
      /// Display override: when set, the map renders in this text-char mode
      /// instead of its charset's own ("From charset" = UNKNOWN, the editor
      /// default). Persisted with the map; the export never looks at it.
      /// </summary>
      public TextCharMode       AlternativeMode = TextCharMode.UNKNOWN;

      /// <summary>
      /// Past snapshots of this map kept around as named, read-only points
      /// the user can return to. Persisted with the project; never exported.
      /// Always empty inside a <see cref="MapRevision.Snapshot"/> (no nesting).
      /// </summary>
      public List<MapRevision>  Revisions = new List<MapRevision>();


      /// <summary>
      /// How many editor tile layers a map gets: the Background plus
      /// DEFAULT_LAYER_COUNT - 1 upper layers. THE single place to change to
      /// add or drop layers - the layer list, the render path, the hit tests,
      /// the "move to layer" popup menus and the load path all work off
      /// Layers.Count, never off a hard-coded number.
      /// </summary>
      public const int DEFAULT_LAYER_COUNT = 5;

      /// <summary>
      /// Ensures the map has at least <paramref name="MinLayerCount"/> editor
      /// tile layers (default <see cref="DEFAULT_LAYER_COUNT"/>: Background +
      /// the upper layers). Newly-added upper layers match
      /// the Background's dimensions and are filled with -1 (empty/transparent
      /// tiles, no colour override). Background (Layers[0]) is left untouched.
      /// Called on load of pre-layer files and on new-map creation. The layer
      /// list is treated as data, so a future custom count is a trivial change.
      /// </summary>
      public void EnsureDefaultLayers( int MinLayerCount = DEFAULT_LAYER_COUNT )
      {
        if ( Layers.Count == 0 )
        {
          Layers.Add( new MapLayer() { Name = "Background" } );
        }
        int w     = Layers[0].Tiles.Width;
        int h     = Layers[0].Tiles.Height;
        int charW = w * TileSpacingX;
        int charH = h * TileSpacingY;
        while ( Layers.Count < MinLayerCount )
        {
          var layer = new MapLayer() { Name = "Layer " + Layers.Count };
          layer.Tiles.Resize( w, h );
          for ( int j = 0; j < h; ++j )
          {
            for ( int i = 0; i < w; ++i )
            {
              layer.Tiles[i, j] = -1;
            }
          }
          layer.TileColorOverrides.Resize( charW, charH );
          for ( int j = 0; j < charH; ++j )
          {
            for ( int i = 0; i < charW; ++i )
            {
              layer.TileColorOverrides[i, j] = -1;
            }
          }
          Layers.Add( layer );
        }
      }
    };

    public class ExportSettings
    {
      public class AssemblySettings
      {
        public bool   PrefixWith = true;
        public string Prefix = "!byte ";
        public bool   WrapAt = true;
        public int    WrapByteCount = 8;
        public bool   ExportHex = true;
        public bool   VariableNameLabelPrefixEnabled = false;
        public string VariableNameLabelPrefix = "";
        public bool   IncludeSemicolonAfterSimpleLabels = false;
        public bool   MapSizeCommentEnabled = true;
        public string CommentChars = ";";
        public bool   EmptyTileCompressionEnabled = false;
        public int    EmptyTileIndex = 0;
        public bool   SaveOnExport = false;
        public string ExportDirectory = "";

        public string ExportFilename = "";
        public bool   ExportTilesetColors = true;
        public bool   ExportMapColors = true;
        public bool   ExportMapAsCharAndColors = false;
        public bool   AddFilenamespace = false;
        public string Filenamespace = "";
        public bool   WrapMapData = true;
        public bool   ExportCharset = false;
        public string CharsetExportDirectory = "";
        public string CharsetExportFilename = "";
        public bool   AlwaysOverwrite = false;
        public bool   ExportPassableBitfields = false;

        public bool   ExportPassableBitfieldsAsBinary = false;
        public bool   ExportMarkers = true;
        public string PrefixCode = "";
      }

      public class BinarySettings
      {
        public bool   PrefixLoadAddress = false;
        public string PrefixLoadAddressHex = "";
      }

      public class GameBinarySettings
      {
        public bool   ExportMarkers = true;
        public bool   ExportColors = true;
        public bool   ExportPassableBits = true;
        public bool   PrefixLoadAddress = false;
        public string PrefixLoadAddressHex = "";
        public bool   SaveOnExport = false;
        public string ExportDirectory = "";
        public string ExportFilename = "";
        // v18: per-method charset export + .def sidecar toggle
        public bool   ExportCharset = false;
        public string CharsetExportDirectory = "";
        public string CharsetExportFilename = "";
        public bool   CharsetPrefixLoadAddress = false;
        public string CharsetPrefixLoadAddressHex = "";
        public bool   GenerateDefFile = true;
        // v19: opt-in header-constants sidecar (map_header.asm)
        public bool   ExportHeaderAsm = false;
        // v20: optional directory for map_header.asm. Empty -> beside the .bin.
        public string HeaderAsmDirectory = "";
        // v21: per-export filename for map_header.asm, plus opt-in marker
        // labels sidecar (a file mapping ExportSymbol -> TagID).
        public string HeaderAsmFilename = "map_header.asm";
        public bool   ExportMarkerLabels = false;
        public string MarkerLabelsDirectory = "";
        public string MarkerLabelsFilename = "map_markers.asm";
        // v22: user-supplied prefix text prepended to each sidecar (includes, etc.).
        public string HeaderAsmPrefix = "";
        public string MarkerLabelsPrefix = "";
        // v23: opt-in entity-labels sidecar (ExportSymbol -> TagID for entities).
        public bool   ExportEntityLabels = false;
        public string EntityLabelsDirectory = "";
        public string EntityLabelsFilename = "map_entities.asm";
        public string EntityLabelsPrefix = "";
        // v24: opt-in map-strings sidecar (per-project named text scripts ->
        // Dreadhold-style byte stream + MAP_STRING_LO/HI tables + index consts).
        public bool   ExportMapStrings = false;
        public string MapStringsDirectory = "";
        public string MapStringsFilename = "map_strings.asm";
        public string MapStringsPrefix = "";
        // v25: max export size warning. When MaxExportSizeEnabled is true and
        // MaxExportSizeText parses to a non-zero decimal byte count, exporting
        // data larger than that (including the 2-byte load-address prefix when
        // enabled) pops a warning after the file is written. 0 / unparseable /
        // disabled = no check.
        public bool   MaxExportSizeEnabled = false;
        public string MaxExportSizeText = "0";
        // v26: optional post-export compression of the exported map (Bitfire's dali).
        // When CompressMap is true and CompressFilename is non-empty, the exported
        // map file is compressed with the Compressor (currently only "ZX0" via the
        // bundled dali.exe) and written as a SECOND file beside the main one. The
        // original is never replaced. CompressFilename is used verbatim (no added
        // extension).
        public bool   CompressMap = false;
        public string Compressor = "ZX0";
        public string CompressFilename = "";
        // v27: output directory for the compressed map (blank = beside the .bin).
        public string CompressDirectory = "";
        // v28: override the compressed file's load address (--relocate-origin).
        // Only applied when OverrideLoadAddress is true and the hex is valid.
        public bool   OverrideLoadAddress = false;
        public string OverrideLoadAddressHex = "$0000";
        // v29: charset-labels + map-labels sidecars. Both land in the CHARSET
        // export directory (CharsetExportDirectory), so they carry no
        // directory field. The ExportCharset / CharsetExportFilename fields
        // above are DEAD since v29 (the per-charset ExportEnabled/ExportName
        // replaced them) but keep being written and read so the chunk's
        // sequential layout stays stable — and they seed the migration once.
        public bool   ExportCharsetLabels = true;
        public string CharsetLabelsFilename = "map_charsets.asm";
        public string CharsetLabelsPrefix = "";
        public bool   ExportMapLabels = true;
        public string MapLabelsFilename = "map_names.asm";
        public string MapLabelsPrefix = "";
        // Per-map export (appended after v29's fields, read with a length
        // guard): the charset file name pattern - one charset file per map,
        // numbered like the map files (ExportFilename is the map file name
        // pattern). "" = no charset files.
        public string CharsetFilenamePattern = "CHARSET_MAP_%d.bin";
        // Charset compression (appended after the pattern, guarded reads):
        // with CompressCharsets on and a CharsetCompressFilename, each map's
        // charset file also gets a compressed copy beside it - a SECOND file
        // in the charset export directory, named by that %d pattern (e.g.
        // CHARSET_MAP_%d.zx0) - made by CharsetCompressor; the charset file
        // itself stays. CharsetOverrideLoadAddress[Hex] relocates it
        // (--relocate-origin) like OverrideLoadAddress does for the map.
        public bool   CompressCharsets = false;
        public string CharsetCompressor = "ZX0";
        public bool   CharsetOverrideLoadAddress = false;
        public string CharsetOverrideLoadAddressHex = "$0000";
        public string CharsetCompressFilename = "";
      }

      public class TargetSettings
      {
        public string TargetFilename = "";
      }

      public int    ExportDataIndex = 0;
      public int    ExportOrientationIndex = 0;
      public int    ExportMethodIndex = 0;

      public AssemblySettings     Assembly = new AssemblySettings();
      public BinarySettings       Binary = new BinarySettings();
      public BinarySettings       CharsetBinary = new BinarySettings();
      public GameBinarySettings   GameBinary = new GameBinarySettings();
      public TargetSettings       CharsetProject = new TargetSettings();
      public TargetSettings       Charscreen = new TargetSettings();
    };


    /// <summary>
    /// The project's character sets, each with its own tile library. Never
    /// empty — index 0 is the default set every map starts on. Add/remove
    /// ONLY through AddCharset / DuplicateCharset / InsertCharset /
    /// RemoveCharset so every index reference (maps, revision snapshots,
    /// entity previews, the tab selection) is shifted along.
    /// </summary>
    public List<MapCharset>             Charsets = new List<MapCharset>() { new MapCharset() };
    public List<MarkerType>             MarkerTypes = new List<MarkerType>();
    public List<EntityType>             EntityTypes = new List<EntityType>();
    /// <summary>The archetype properties every entity type has a value of, in schema (= export) order.</summary>
    public List<EntityProperty>         EntityProperties = new List<EntityProperty>();
    public List<MapString>              MapStrings = new List<MapString>();
    /// <summary>The custom text exports in list order (see CustomExport).</summary>
    public List<CustomExport>           CustomExports = new List<CustomExport>();
    public List<Map>                    Maps = new List<Map>();

    public string                       ExternalCharset = "";
    public int                          BackgroundColor = 0;
    public int                          MultiColor1 = 0;
    public int                          MultiColor2 = 0;
    public int                          BGColor4 = 0;
    /// <summary>
    /// C64 palette index (0..15) written into TileColorOverrides[x,y] when
    /// shift+left-clicking. -1 has been reserved as "no override" elsewhere
    /// in the codebase, so the default 0 is fine here — we always write a
    /// real color when the gesture fires.
    /// </summary>
    public int                          ShiftClickBlankColor = 0;
    /// <summary>
    /// Legacy C64-palette-index canvas background (0..15). Kept for back-
    /// compat with project files that predate <see cref="DesignerBackgroundColorARGB"/>;
    /// new code should prefer the ARGB form. Value is irrelevant when the
    /// ARGB form is set (its alpha is non-zero).
    /// </summary>
    public int                          DesignerBackgroundColor = 0;
    /// <summary>
    /// True ARGB color for the designer canvas background. The canvas isn't
    /// part of any export and never had to be limited to the C64 palette,
    /// so this field lets the user pick any color via a standard color
    /// picker. Sentinel <c>0</c> (alpha = 0) means "not set; fall back to
    /// the legacy palette-index field." Real picks always have alpha = 0xFF.
    /// </summary>
    public uint                         DesignerBackgroundColorARGB = 0;

    /// <summary>
    /// This mode is used to display/build the tiles
    /// </summary>
    public TextMode                     Mode = TextMode.COMMODORE_40_X_25_HIRES;
    public bool                         ShowGrid = false;
    /// <summary>
    /// State of the Auto-tiling toggle on the Map tab. When true, the
    /// editor's auto-tiling logic runs after each tile placement.
    /// Persisted per-project so the editor opens with the same toggle
    /// state the user had when last saving.
    /// </summary>
    public bool                         AutoTiling = false;
    /// <summary>
    /// State of the "lock placement color" toggle on the Map tab. When true,
    /// picking a new tile from the tile list no longer resets the toolbar's
    /// tile-placement color back to "Default" — the user's chosen placement
    /// color sticks across tile selections. Persisted per-project exactly
    /// like <see cref="AutoTiling"/> so the editor reopens with the same
    /// toggle state.
    /// </summary>
    public bool                         LockTilePlacementColor = false;

    /// <summary>
    /// Optional path to a .spriteproject file whose animations the map
    /// editor's Sprites panel places as animated preview instances. Stored
    /// relative to the project base path when the document belongs to a
    /// project (same convention as ExternalCharset). Empty = none. The
    /// sprite INSTANCES themselves are session-only and never persisted —
    /// only this path and the selected animation id are.
    /// </summary>
    public string                       SpriteProjectFilename = "";
    /// <summary>
    /// The authored Overlay.AnimationID selected in the Sprites panel's
    /// animation dropdown. -1 = none. Kept even when the sprite file is
    /// missing/reloaded so a later fix restores the selection.
    /// </summary>
    public int                          SelectedSpriteAnimID = -1;

    /// <summary>
    /// Number of C64 character rows (8 px each) reserved at the TOP of the
    /// game screen for UI/HUD. Used by the map editor's fullscreen preview:
    /// the map is fitted and centered as if those rows sat above it. 0 =
    /// whole screen is map.
    /// </summary>
    public int                          FullscreenReservedTopLines = 0;

    /// <summary>
    /// Whether the Sprites panel's preview instances are drawn on the map.
    /// Default true (matches pre-persistence behavior).
    /// </summary>
    public bool                         ShowMapSprites = true;

    /// <summary>
    /// Per-project CRT display-filter master switch (the "Filter enabled"
    /// checkbox on the Map tab).
    /// </summary>
    public bool                         DisplayFiltersEnabled = false;

    /// <summary>
    /// Serialized per-project CRT filter pipeline (opaque here — the format
    /// is FilterPipeline.SaveToBuffer, parsed only by the editor). null =
    /// the file predates per-project filters; the editor seeds it from the
    /// global settings pipeline on load.
    /// </summary>
    public GR.Memory.ByteBuffer         DisplayFilterData = null;

    /// <summary>Outline paint-mode tool settings (see the class comment).</summary>
    public MapOutlineToolSettings       OutlineToolSettings = new MapOutlineToolSettings();

    /// <summary>
    /// Font pick for the Map memo box ("" = the control's default font).
    /// Project-wide, applied to new typing / the current selection; the
    /// memo CONTENT carries its own per-run fonts in its RTF regardless.
    /// </summary>
    public string                       MemoFontFamily = "";
    public int                          MemoFontSize = 9;

    /// <summary>
    /// Serialized geometry of the (modeless) Map-memo popup window —
    /// GR.Forms.WindowStateManager string; "" = never opened / default
    /// placement. Per-project so the notes window reopens where it was
    /// left. Ride-along state: changing it never dirties the document.
    /// </summary>
    public string                       MemoWindowPlacement = "";

    /// <summary>
    /// Optional path to a binary font file used when rendering the Map
    /// Strings tab's preview canvas. The expected format matches what the
    /// game-binary export emits: a 2-byte little-endian load-address header
    /// followed by 8 bytes per glyph. When empty (or the file can't be
    /// loaded), the preview falls back to the project's main charset.
    /// </summary>
    public string                       MapStringsPreviewFontPath = "";

    /// <summary>
    /// Map Strings preview: starting charset index for the lowercase letter
    /// run (a..z). Used so 'a' renders at <c>MapStringsLowercaseIndex</c>,
    /// 'b' at +1, etc. Defaults to 1, matching the C64 unshifted charset
    /// where there is no separate lowercase block — users with a custom
    /// upper+lower charset (e.g. Dreadhold's UICharset) override this.
    /// </summary>
    public int                          MapStringsLowercaseIndex = 1;
    /// <summary>
    /// Map Strings preview: starting charset index for the uppercase letter
    /// run (A..Z). Defaults to 1 (C64 standard: 'A' = $01).
    /// </summary>
    public int                          MapStringsUppercaseIndex = 1;
    /// <summary>
    /// Map Strings preview: starting charset index for the digit run (0..9).
    /// Defaults to 48 ($30, C64 standard).
    /// </summary>
    public int                          MapStringsNumbersIndex = 48;
    /// <summary>
    /// Map Strings: width (in characters) of the runtime text area used for
    /// center / right justification at export time. Defaults to 40, the C64
    /// standard screen width. Padding is applied as leading spaces so the
    /// runtime can write the bytes straight to screen RAM.
    /// </summary>
    public int                          MapStringsTextAreaWidth = 40;
    /// <summary>
    /// Free-form scratch text shown on the Map Strings tab (below the
    /// Add/Delete buttons). Pure authoring convenience — a place to paste a
    /// block of text and copy line fragments from. Never exported; persisted
    /// with the project so it survives reopen.
    /// </summary>
    public string                       MapStringsScratchText = "";
    /// <summary>
    /// Index of the inner KryptonNavigator tab that was selected when
    /// the project was last saved. Restored on load so the editor opens
    /// on the same page the user was working on. Default 0 = the Map
    /// (tabEditor) page.
    /// </summary>
    public int                          LastSelectedTabIndex = 0;
    /// <summary>
    /// Opacity of the grid overlay drawn on the map editor (0..100).
    /// 100 = opaque white grid lines (legacy behaviour); 0 = invisible
    /// (equivalent to ShowGrid=false). Each grid pixel is alpha-blended
    /// against the map underneath at this percentage. Stored per-project
    /// so different maps can have visually-distinct grid emphasis.
    /// </summary>
    public int                          GridOpacity = 100;
    /// <summary>
    /// Opacity (0..100) of the map-bounds rectangle drawn while the grid
    /// is HIDDEN (with the grid on, the grid itself shows the bounds).
    /// 0 disables the bounds overlay. Default ≈ the original fixed value.
    /// </summary>
    public int                          MapBoundsOpacity = 55;
    public bool                         ShowCharacterListGrid = false;
    /// <summary>
    /// Index into <see cref="Maps"/> of the map the user had selected when
    /// the project was last saved. -1 = "no preference, just pick the first
    /// map." Restored on load so the editor reopens on the map the user
    /// was working on.
    /// </summary>
    public int                          CurrentMapIndex = -1;
    /// <summary>
    /// Index into <see cref="Maps"/> of the map runtime code should treat as
    /// the level's starting map. Exported as a single byte right after the
    /// map count in the game binary, so the runtime can branch on it
    /// without scanning the whole map list. Defaults to 0 = the first map.
    /// </summary>
    public int                          StartMapIndex = 0;
    /// <summary>
    /// Index into <see cref="Charsets"/> of the character set selected on the
    /// editor's Character Set tab. Persisted like CurrentMapIndex; clamped on
    /// load. Editor view state — changing it never dirties the document.
    /// </summary>
    public int                          CurrentCharsetIndex = 0;
    /// <summary>
    /// "Show charset for selected map": when true the Character Set tab
    /// re-selects the current map's charset each time the tab is opened.
    /// </summary>
    public bool                         CharsetTabFollowsMap = true;
    /// <summary>
    /// Character Set tab: height of the character list (the splitter under
    /// it) in thousandths of its column's height, one value for the project
    /// - every charset shows with it. -1 = never set, keep the editor's
    /// default. Editor view state: rides along with the next real save, never
    /// dirties the document.
    /// </summary>
    public int                          CharacterListHeightPermille = -1;
    /// <summary>
    /// Vestigial. The map editor's "Keep map character aspect ratio" toggle
    /// was removed once rendering switched to integer-scale (which preserves
    /// aspect by construction), so nothing reads this anymore. The field and
    /// its read/write in the MAP_PROJECT_INFO chunk are retained ONLY to keep
    /// that chunk's fixed sequential byte layout stable — it sits mid-sequence
    /// (version >= 2), so dropping the I32 would shift every field after it
    /// and misread existing project files. Do not remove.
    /// </summary>
    public bool                         KeepCharacterAspectRatio = false;
    public int                          CharactersPerRow = 16;
    public int                          CharacterEditorMode = 1;
    public int                          ColorSwatchSize = 16;
    public ExportSettings               Settings = new ExportSettings();



    public MapProject()
    {
      // Charset 0 seeds itself with the default font (MapCharset ctor).
    }



    public void Clear()
    {
      ResetCharsetsToSingleDefault();
      Maps.Clear();
      MapStrings.Clear();
      CustomExports.Clear();
      ExternalCharset = "";
      CharactersPerRow = 16;
      CharacterEditorMode = 1;
      CharacterListHeightPermille = -1;
      SpriteProjectFilename = "";
      SelectedSpriteAnimID = -1;
      FullscreenReservedTopLines = 0;
      ShowMapSprites = true;
      DisplayFiltersEnabled = false;
      DisplayFilterData = null;
      OutlineToolSettings = new MapOutlineToolSettings();
      MemoFontFamily = "";
      MemoFontSize = 9;
      Settings = new ExportSettings();
    }



    /// <summary>
    /// Appends a new custom export named Name with the next ID (the highest
    /// existing one + 1, so the first is 1) and returns it. Nothing refers to
    /// these IDs, so an ID freed by deleting the newest definition is handed
    /// out again.
    /// </summary>
    public CustomExport AddCustomExport( string Name )
    {
      int highest = 0;
      foreach ( var export in CustomExports )
      {
        if ( export.ID > highest )
        {
          highest = export.ID;
        }
      }
      var result = new CustomExport() { ID = highest + 1, Name = Name ?? "" };
      CustomExports.Add( result );
      return result;
    }



    /// <summary>
    /// Every line break (CRLF, lone CR, lone LF) as CRLF - the canonical form
    /// of the custom export memos, so what the text boxes hold, what is saved
    /// and what a template renders never differ by line endings alone.
    /// </summary>
    public static string NormalizeLineEndings( string Text )
    {
      if ( string.IsNullOrEmpty( Text ) )
      {
        return "";
      }
      return System.Text.RegularExpressions.Regex.Replace( Text, "\r\n|\r|\n", "\r\n" );
    }



    // ---- Multiple character sets -----------------------------------------

    /// <summary>
    /// Back to exactly one default charset slot, KEEPING slot 0's objects:
    /// the editor binds Charsets[0].Charset (characterEditor.CharsetUpdated)
    /// and the legacy MAP_CHARSET read replaces that object's content in
    /// place, exactly as the single-charset code did. The tile list is
    /// emptied too, so a reused instance never concatenates MAP_TILE chunks
    /// onto stale tiles.
    /// </summary>
    private void ResetCharsetsToSingleDefault()
    {
      if ( Charsets.Count == 0 )
      {
        Charsets.Add( new MapCharset() );
      }
      if ( Charsets.Count > 1 )
      {
        Charsets.RemoveRange( 1, Charsets.Count - 1 );
      }
      var first = Charsets[0];
      first.Tiles.Clear();
      first.DisplayName = "";
      first.ExportName = "";
      first.ExportEnabled = true;
      first.Standalone = false;
      first.RightClickAction = "";
      first.ShiftClickBlankTile = "";
      first.EntityTiles.Clear();
      // first.Charset is deliberately untouched: a file without MAP_CHARSET
      // keeps the previous art, exactly as before this change.
      CurrentCharsetIndex = 0;
      CharsetTabFollowsMap = true;
    }



    /// <summary>
    /// Grows the list with default slots so META / ENTRY chunks may arrive in
    /// any order. Index 0 always exists.
    /// </summary>
    private MapCharset EnsureCharsetSlot( int Index )
    {
      while ( Charsets.Count <= Index )
      {
        Charsets.Add( new MapCharset() );
      }
      return Charsets[Index];
    }



    /// <summary>
    /// Pulls every charset reference back into range after a load (stale
    /// files, charsets dropped by an older build).
    /// </summary>
    private void ClampCharsetReferences()
    {
      int max = Charsets.Count - 1;
      CurrentCharsetIndex = Math.Max( 0, Math.Min( max, CurrentCharsetIndex ) );
      foreach ( var map in Maps )
      {
        map.CharsetIndex = Math.Max( 0, Math.Min( max, map.CharsetIndex ) );
        foreach ( var revision in map.Revisions )
        {
          if ( revision.Snapshot != null )
          {
            revision.Snapshot.CharsetIndex = Math.Max( 0, Math.Min( max, revision.Snapshot.CharsetIndex ) );
          }
        }
      }
      foreach ( var entityType in EntityTypes )
      {
        entityType.PreviewCharsetIndex = Math.Max( 0, Math.Min( max, entityType.PreviewCharsetIndex ) );
      }
    }



    /// <summary>
    /// Out-of-range indexes (stale files, removed charsets) fall back to
    /// charset 0 — never throws.
    /// </summary>
    public MapCharset CharsetAt( int Index )
    {
      if ( ( Index < 0 )
      ||   ( Index >= Charsets.Count ) )
      {
        return Charsets[0];
      }
      return Charsets[Index];
    }



    /// <summary>The charset (and tile library) a map is painted with; null → charset 0.</summary>
    public MapCharset CharsetOf( Map map )
    {
      return CharsetAt( ( map == null ) ? 0 : map.CharsetIndex );
    }



    /// <summary>
    /// Live maps (the Maps list) bound to the charset. Revision snapshots and
    /// the editor's scratch maps are not included. A map whose index is out
    /// of range counts as bound to charset 0, matching CharsetOf.
    /// </summary>
    public List<Map> MapsUsingCharset( int Index )
    {
      var result = new List<Map>();
      if ( ( Index < 0 )
      ||   ( Index >= Charsets.Count ) )
      {
        return result;
      }
      foreach ( var map in Maps )
      {
        if ( CharsetOf( map ) == Charsets[Index] )
        {
          result.Add( map );
        }
      }
      return result;
    }



    /// <summary>
    /// False when it is the last charset or a live map uses it; Users then
    /// lists those maps' names. Revision snapshots and scratch maps never
    /// block (their references fall back to charset 0 on removal).
    /// </summary>
    public bool CanRemoveCharset( int Index, out List<string> Users )
    {
      Users = new List<string>();
      if ( ( Index < 0 )
      ||   ( Index >= Charsets.Count )
      ||   ( Charsets.Count <= 1 ) )
      {
        return false;
      }
      foreach ( var map in MapsUsingCharset( Index ) )
      {
        Users.Add( map.Name );
      }
      return ( Users.Count == 0 );
    }



    // ---- Entity tiles (one per charset, see MapCharset.EntityTiles) ----

    /// <summary>The type's tile on this map: its tile in the map's charset, -1 = none.</summary>
    public int EntityTileOf( Map map, EntityType Type )
    {
      return CharsetOf( map ).EntityTileOf( Type );
    }



    /// <summary>
    /// Drops a type's tile from every charset - call it when the type is
    /// deleted and before a new type takes its ID (IDs are reused).
    /// </summary>
    public void ForgetEntityType( EntityType Type )
    {
      if ( Type == null )
      {
        return;
      }
      foreach ( var cs in Charsets )
      {
        cs.EntityTiles.Remove( Type.ID );
      }
    }



    /// <summary>Bytes per entity record in the game binary (MAP_ENTITY_SIZE).</summary>
    public const int GAME_BINARY_ENTITY_STRIDE = 11;
    /// <summary>Largest archetype property record: the game reads it through an 8-bit offset.</summary>
    public const int ENTITY_PROPERTY_RECORD_MAX_SIZE = 256;



    /// <summary>One property's place in an archetype property record (see EntityPropertyLayout).</summary>
    public class EntityPropertyField
    {
      public EntityProperty Property = null;
      /// <summary>Byte offset in the record (ENTITY_PROP_&lt;symbol&gt;).</summary>
      public int            Offset = 0;
      /// <summary>Bytes the value takes: 2 for a WORD (little-endian), else 1 (a BOOL shares its flag byte).</summary>
      public int            Size = 1;
      /// <summary>BOOL only: its bit in the flag byte (ENTITY_PROP_&lt;symbol&gt;_MASK); 0 for the others.</summary>
      public byte           BitMask = 0;
    };



    /// <summary>
    /// Where each property sits in an archetype property record, which is the
    /// same for every type: the numeric properties first, in schema order
    /// (BYTE = 1 byte, WORD = 2 bytes little-endian), then the BOOL
    /// properties as bits, eight per byte in schema order, bit 0 first.
    /// Returned in record order; RecordSize is the record's byte count.
    /// </summary>
    public List<EntityPropertyField> EntityPropertyLayout( out int RecordSize )
    {
      var fields = new List<EntityPropertyField>();
      int offset = 0;
      foreach ( var property in EntityProperties )
      {
        if ( property.Kind == EntityPropertyKind.BOOL )
        {
          continue;
        }
        int size = ( property.Kind == EntityPropertyKind.WORD ) ? 2 : 1;
        fields.Add( new EntityPropertyField() { Property = property, Offset = offset, Size = size } );
        offset += size;
      }
      int flagIndex = 0;
      foreach ( var property in EntityProperties )
      {
        if ( property.Kind != EntityPropertyKind.BOOL )
        {
          continue;
        }
        fields.Add( new EntityPropertyField()
        {
          Property = property,
          Offset   = offset + flagIndex / 8,
          Size     = 1,
          BitMask  = (byte)( 1 << ( flagIndex % 8 ) )
        } );
        ++flagIndex;
      }
      RecordSize = offset + ( flagIndex + 7 ) / 8;
      return fields;
    }



    /// <summary>The largest value a property of Kind holds (BOOL: 1).</summary>
    public static int EntityPropertyMaxValue( EntityPropertyKind Kind )
    {
      switch ( Kind )
      {
        case EntityPropertyKind.BOOL:
          return 1;
        case EntityPropertyKind.WORD:
          return 65535;
        default:
          return 255;
      }
    }



    /// <summary>Type's value of Property: 0 / false without an entry, clamped to the kind's range.</summary>
    public static int EntityPropertyValueOf( EntityType Type, EntityProperty Property )
    {
      int value;
      if ( ( Type == null )
      ||   ( Property == null )
      ||   ( !Type.PropertyValues.TryGetValue( Property.ID, out value ) ) )
      {
        return 0;
      }
      return Math.Max( 0, Math.Min( EntityPropertyMaxValue( Property.Kind ), value ) );
    }



    /// <summary>Sets Type's value of Property, clamped to the kind's range; the default 0 / false is stored as "no entry".</summary>
    public static void SetEntityPropertyValue( EntityType Type, EntityProperty Property, int Value )
    {
      if ( ( Type == null )
      ||   ( Property == null ) )
      {
        return;
      }
      Value = Math.Max( 0, Math.Min( EntityPropertyMaxValue( Property.Kind ), Value ) );
      if ( Value == 0 )
      {
        Type.PropertyValues.Remove( Property.ID );
      }
      else
      {
        Type.PropertyValues[Property.ID] = Value;
      }
    }



    /// <summary>Drops every type's values of properties that are not in EntityProperties (a deleted property's ID may be reused).</summary>
    public void PruneEntityPropertyValues()
    {
      var liveIds = new HashSet<int>();
      foreach ( var property in EntityProperties )
      {
        liveIds.Add( property.ID );
      }
      foreach ( var type in EntityTypes )
      {
        var stale = new List<int>();
        foreach ( int id in type.PropertyValues.Keys )
        {
          if ( !liveIds.Contains( id ) )
          {
            stale.Add( id );
          }
        }
        foreach ( int id in stale )
        {
          type.PropertyValues.Remove( id );
        }
      }
    }



    /// <summary>The ID for a new archetype property: one past the largest in use, 0 for the first.</summary>
    public int NextEntityPropertyID()
    {
      int next = 0;
      foreach ( var property in EntityProperties )
      {
        next = Math.Max( next, property.ID + 1 );
      }
      return next;
    }



    /// <summary>
    /// An export symbol made from a property name: letters and digits
    /// upper-cased, every other run of characters one underscore, a leading
    /// underscore when it would start with a digit ("Max health" gives
    /// MAX_HEALTH). "" for a name without letters or digits.
    /// </summary>
    public static string EntityPropertySymbolFromName( string Name )
    {
      var sb = new StringBuilder();
      bool separatorPending = false;
      foreach ( char c in ( Name ?? "" ) )
      {
        if ( ( ( c >= 'a' ) && ( c <= 'z' ) )
        ||   ( ( c >= 'A' ) && ( c <= 'Z' ) )
        ||   ( ( c >= '0' ) && ( c <= '9' ) ) )
        {
          if ( ( separatorPending )
          &&   ( sb.Length > 0 ) )
          {
            sb.Append( '_' );
          }
          separatorPending = false;
          sb.Append( char.ToUpperInvariant( c ) );
        }
        else
        {
          separatorPending = true;
        }
      }
      string symbol = sb.ToString();
      if ( ( symbol.Length > 0 )
      &&   ( symbol[0] >= '0' )
      &&   ( symbol[0] <= '9' ) )
      {
        symbol = "_" + symbol;
      }
      return symbol;
    }



    /// <summary>Type's archetype property record (EntityPropertyLayout order, RecordSize bytes).</summary>
    public GR.Memory.ByteBuffer BuildEntityPropertyRecord( EntityType Type )
    {
      int recordSize;
      var fields = EntityPropertyLayout( out recordSize );
      var record = new GR.Memory.ByteBuffer( (uint)recordSize, 0 );
      foreach ( var field in fields )
      {
        int value = EntityPropertyValueOf( Type, field.Property );
        if ( field.BitMask != 0 )
        {
          if ( value != 0 )
          {
            record.SetU8At( field.Offset, (byte)( record.ByteAt( field.Offset ) | field.BitMask ) );
          }
        }
        else if ( field.Size == 2 )
        {
          record.SetU16At( field.Offset, (ushort)value );
        }
        else
        {
          record.SetU8At( field.Offset, (byte)value );
        }
      }
      return record;
    }



    /// <summary>
    /// What stops a game-binary export: a property without an export symbol,
    /// with one that is not a label, with one another property (or, through
    /// the ENTITY_ prefix, an entity type) already has, or a record over
    /// ENTITY_PROPERTY_RECORD_MAX_SIZE bytes. Empty when the export may go.
    /// </summary>
    public List<string> GetEntityPropertyErrors()
    {
      var errors = new List<string>();
      var labelRegex = new System.Text.RegularExpressions.Regex( "^[A-Za-z_][A-Za-z0-9_]*$" );
      var owners = new Dictionary<string, EntityProperty>( StringComparer.Ordinal );
      foreach ( var property in EntityProperties )
      {
        string symbol = property.ExportSymbol ?? "";
        string name   = string.IsNullOrEmpty( property.Name ) ? "(unnamed)" : property.Name;
        if ( symbol.Length == 0 )
        {
          errors.Add( "entity property '" + name + "' has no export symbol - set one on the Entities tab" );
          continue;
        }
        if ( !labelRegex.IsMatch( symbol ) )
        {
          errors.Add( "entity property '" + name + "' has the export symbol '" + symbol
                    + "', which is not a valid label (letters, digits and _ only, not starting with a digit)" );
          continue;
        }
        EntityProperty owner;
        if ( owners.TryGetValue( symbol, out owner ) )
        {
          errors.Add( "entity properties '" + owner.Name + "' and '" + name + "' both have the export symbol '" + symbol + "'" );
          continue;
        }
        owners[symbol] = property;
        foreach ( var type in EntityTypes )
        {
          // Type labels are ENTITY_<symbol>, property labels ENTITY_PROP_<symbol>[_MASK].
          if ( ( type.ExportSymbol == "PROP_" + symbol )
          ||   ( type.ExportSymbol == "PROP_" + symbol + "_MASK" ) )
          {
            errors.Add( "entity property '" + name + "' and entity type '" + type.Name
                      + "' would both define the label ENTITY_" + type.ExportSymbol );
          }
        }
      }
      int recordSize;
      EntityPropertyLayout( out recordSize );
      if ( recordSize > ENTITY_PROPERTY_RECORD_MAX_SIZE )
      {
        errors.Add( "the entity property record is " + recordSize + " bytes; it must fit in "
                  + ENTITY_PROPERTY_RECORD_MAX_SIZE + " (the game reads it through an 8-bit offset)" );
      }
      return errors;
    }



    /// <summary>
    /// The placed entities of UsedOn grouped by type and by the charset of
    /// the map they sit on - a type keeps one tile per charset, so the
    /// charset is what decides their picture. One entry per type and charset
    /// with at least one entity, in EntityTypes order, then by charset index.
    /// Its maps keep the order of UsedOn and Count adds them all up (disabled
    /// entities too - they are exported all the same). Entities whose type
    /// no longer exists are left out.
    /// </summary>
    public List<EntityCharsetUsage> EntityUsageByCharset( IEnumerable<Map> UsedOn )
    {
      var usageByType = new Dictionary<int, SortedDictionary<int, EntityCharsetUsage>>();
      foreach ( var map in UsedOn )
      {
        int charsetIndex = Charsets.IndexOf( CharsetOf( map ) );
        foreach ( var entity in map.Entities )
        {
          SortedDictionary<int, EntityCharsetUsage> perCharset;
          if ( !usageByType.TryGetValue( entity.Type, out perCharset ) )
          {
            perCharset = new SortedDictionary<int, EntityCharsetUsage>();
            usageByType[entity.Type] = perCharset;
          }
          EntityCharsetUsage usage;
          if ( !perCharset.TryGetValue( charsetIndex, out usage ) )
          {
            usage = new EntityCharsetUsage() { CharsetIndex = charsetIndex };
            perCharset[charsetIndex] = usage;
          }
          // a map's entities are walked in one go: it can only be the last one added
          if ( ( usage.Maps.Count == 0 )
          ||   ( usage.Maps[usage.Maps.Count - 1] != map ) )
          {
            usage.Maps.Add( map );
          }
          ++usage.Count;
        }
      }

      var result = new List<EntityCharsetUsage>();
      foreach ( var type in EntityTypes )
      {
        SortedDictionary<int, EntityCharsetUsage> perCharset;
        if ( usageByType.TryGetValue( type.ID, out perCharset ) )
        {
          foreach ( var usage in perCharset.Values )
          {
            usage.Type = type;
            result.Add( usage );
          }
          // a damaged file with two types on one ID lists the entities once
          usageByType.Remove( type.ID );
        }
      }
      return result;
    }



    // ---- Usage of a charset's tiles / characters on the maps linked to it ----
    // "Linked" = the maps bound to the charset (their cells index that
    // charset's tile library) plus, from the editor, their scratch
    // workspaces. Maps bound to another charset never count: the same number
    // means a different tile there.

    /// <summary>
    /// The live maps bound to the charset plus the AdditionalMaps bound to it
    /// (the editor passes its scratch workspaces, which mirror their owner).
    /// </summary>
    public List<Map> MapsLinkedTo( MapCharset Charset, IEnumerable<Map> AdditionalMaps )
    {
      var result = new List<Map>();
      foreach ( var map in Maps )
      {
        if ( CharsetOf( map ) == Charset )
        {
          result.Add( map );
        }
      }
      if ( AdditionalMaps != null )
      {
        foreach ( var map in AdditionalMaps )
        {
          if ( ( map != null )
          &&   ( CharsetOf( map ) == Charset )
          &&   ( !result.Contains( map ) ) )
          {
            result.Add( map );
          }
        }
      }
      return result;
    }



    /// <summary>
    /// Number of cells referencing each tile of the charset, over EVERY layer
    /// of the given maps. Transparent cells (-1) and indices beyond the
    /// library are ignored.
    /// </summary>
    public static int[] CountTileUsage( MapCharset Charset, IEnumerable<Map> Maps )
    {
      var usage = new int[Charset.Tiles.Count];
      if ( Maps == null )
      {
        return usage;
      }
      foreach ( var map in Maps )
      {
        if ( map == null )
        {
          continue;
        }
        foreach ( var layer in map.Layers )
        {
          for ( int y = 0; y < layer.Tiles.Height; ++y )
          {
            for ( int x = 0; x < layer.Tiles.Width; ++x )
            {
              int index = layer.Tiles[x, y];
              if ( ( index >= 0 )
              &&   ( index < usage.Length ) )
              {
                ++usage[index];
              }
            }
          }
        }
      }
      return usage;
    }



    /// <summary>
    /// Tiles a bulk "delete unused tiles" must keep although no cell uses
    /// them, each with the reason shown to the user: tile 0 (what an erased
    /// cell falls back to), the export's empty tile, the charset's
    /// right-click and shift-click tiles (stored by name), and every entity
    /// type's tile in this charset (its picture here, placed or not).
    /// </summary>
    public Dictionary<int, string> ProtectedTiles( MapCharset Charset )
    {
      var result = new Dictionary<int, string>();
      int count = Charset.Tiles.Count;
      if ( count == 0 )
      {
        return result;
      }
      AddTileProtection( result, 0, "tile 0" );
      int emptyTile = Settings.Assembly.EmptyTileIndex;
      if ( ( emptyTile >= 0 )
      &&   ( emptyTile < count ) )
      {
        AddTileProtection( result, emptyTile, "the export's empty tile" );
      }
      for ( int i = 0; i < count; ++i )
      {
        if ( ( !string.IsNullOrEmpty( Charset.RightClickAction ) )
        &&   ( Charset.Tiles[i].Name == Charset.RightClickAction ) )
        {
          AddTileProtection( result, i, "the right-click tile" );
        }
        if ( ( !string.IsNullOrEmpty( Charset.ShiftClickBlankTile ) )
        &&   ( Charset.Tiles[i].Name == Charset.ShiftClickBlankTile ) )
        {
          AddTileProtection( result, i, "the shift-click blank tile" );
        }
      }

      foreach ( var type in EntityTypes )
      {
        int tile = Charset.EntityTileOf( type );
        if ( ( tile >= 0 )
        &&   ( tile < count ) )
        {
          AddTileProtection( result, tile, "entity type '" + type.Name + "'" );
        }
      }
      return result;
    }



    private static void AddTileProtection( Dictionary<int, string> Protected, int TileIndex, string Reason )
    {
      string existing;
      if ( Protected.TryGetValue( TileIndex, out existing ) )
      {
        Protected[TileIndex] = existing + ", " + Reason;
      }
      else
      {
        Protected[TileIndex] = Reason;
      }
    }



    /// <summary>
    /// Tiles no cell of a linked map uses (every layer) and that are not
    /// protected - ascending. Empty when no map is linked: with nothing to
    /// check against, nothing may be called unused.
    /// </summary>
    public List<int> UnusedTileIndexes( MapCharset Charset, IEnumerable<Map> AdditionalMaps )
    {
      var result = new List<int>();
      var linked = MapsLinkedTo( Charset, AdditionalMaps );
      if ( linked.Count == 0 )
      {
        return result;
      }
      var usage = CountTileUsage( Charset, linked );
      var keep = ProtectedTiles( Charset );
      for ( int i = 0; i < usage.Length; ++i )
      {
        if ( ( usage[i] == 0 )
        &&   ( !keep.ContainsKey( i ) ) )
        {
          result.Add( i );
        }
      }
      return result;
    }



    /// <summary>
    /// Per character: true when a USED tile of the charset draws it - a tile
    /// placed on a linked map (any layer) or a protected one (see
    /// ProtectedTiles). A character only drawn by tiles nobody places counts
    /// as unused. All true when no map is linked (nothing to check against).
    /// </summary>
    public bool[] UsedCharacters( MapCharset Charset, IEnumerable<Map> AdditionalMaps )
    {
      var used = new bool[Charset.Charset.Characters.Count];
      var linked = MapsLinkedTo( Charset, AdditionalMaps );
      if ( linked.Count == 0 )
      {
        for ( int i = 0; i < used.Length; ++i )
        {
          used[i] = true;
        }
        return used;
      }
      var usage = CountTileUsage( Charset, linked );
      var keep = ProtectedTiles( Charset );
      for ( int i = 0; i < Charset.Tiles.Count; ++i )
      {
        if ( ( usage[i] == 0 )
        &&   ( !keep.ContainsKey( i ) ) )
        {
          continue;
        }
        var tile = Charset.Tiles[i];
        for ( int y = 0; y < tile.Chars.Height; ++y )
        {
          for ( int x = 0; x < tile.Chars.Width; ++x )
          {
            int character = tile.Chars[x, y].Character;
            if ( character < used.Length )
            {
              used[character] = true;
            }
          }
        }
      }
      return used;
    }



    /// <summary>
    /// Appends a fresh charset (default font, empty tile list): colors and
    /// palettes copied from charset 0, the mode the PROJECT mode (the "map"
    /// mode - a map charset by default; another mode is picked per charset on
    /// the Character Set tab). Returns the new index, or -1 when 256 charsets
    /// exist (CharsetIndex is one byte on the wire).
    /// </summary>
    public int AddCharset()
    {
      if ( Charsets.Count >= 256 )
      {
        return -1;
      }
      var cs = new MapCharset();
      CopyModeAndColors( Charsets[0].Charset, cs.Charset );
      cs.SetMode( Lookup.TextCharModeFromTextMode( Mode ) );
      Charsets.Add( cs );
      return Charsets.Count - 1;
    }



    /// <summary>
    /// Deep copy of Charsets[Index] appended at the END (no index churn for
    /// existing maps). DisplayName gets " (copy)"; ExportName is cleared so
    /// two charsets never default to the same output file. -1 when full or
    /// out of range.
    /// </summary>
    public int DuplicateCharset( int Index )
    {
      if ( ( Index < 0 )
      ||   ( Index >= Charsets.Count )
      ||   ( Charsets.Count >= 256 ) )
      {
        return -1;
      }
      var copy = Charsets[Index].Clone();
      copy.DisplayName = ( string.IsNullOrEmpty( copy.DisplayName ) ? ( "Charset " + Index ) : copy.DisplayName ) + " (copy)";
      copy.ExportName = "";
      Charsets.Add( copy );
      return Charsets.Count - 1;
    }



    /// <summary>
    /// Removes the charset and shifts every reference above it down by one.
    /// References that pointed AT it (only possible for revision snapshots,
    /// scratch maps and entity previews — live maps are refused) fall back
    /// to 0. CurrentCharsetIndex shifts like the rest; if it pointed at the
    /// removed charset it lands on the slot now occupying that position (or
    /// the last one). AdditionalMaps = maps living outside Maps (the editor's
    /// scratch workspaces). False when refused (see CanRemoveCharset).
    /// </summary>
    public bool RemoveCharset( int Index, IEnumerable<Map> AdditionalMaps = null )
    {
      List<string> users;
      if ( !CanRemoveCharset( Index, out users ) )
      {
        return false;
      }
      Charsets.RemoveAt( Index );
      foreach ( var map in Maps )
      {
        RemapCharsetIndexAfterRemoval( map, Index );
      }
      if ( AdditionalMaps != null )
      {
        foreach ( var map in AdditionalMaps )
        {
          RemapCharsetIndexAfterRemoval( map, Index );
        }
      }
      foreach ( var entityType in EntityTypes )
      {
        entityType.PreviewCharsetIndex = ShiftIndexAfterRemoval( entityType.PreviewCharsetIndex, Index );
      }
      if ( CurrentCharsetIndex > Index )
      {
        --CurrentCharsetIndex;
      }
      else if ( CurrentCharsetIndex == Index )
      {
        CurrentCharsetIndex = Math.Min( Index, Charsets.Count - 1 );
      }
      return true;
    }



    /// <summary>
    /// Inverse of RemoveCharset (for undo): inserts the charset at Index and
    /// shifts every reference >= Index up by one. Restoring the tab selection
    /// exactly is the caller's job (it may have pointed at the removed slot).
    /// </summary>
    public void InsertCharset( int Index, MapCharset Charset, IEnumerable<Map> AdditionalMaps = null )
    {
      Index = Math.Max( 0, Math.Min( Charsets.Count, Index ) );
      Charsets.Insert( Index, Charset );
      foreach ( var map in Maps )
      {
        RemapCharsetIndexAfterInsert( map, Index );
      }
      if ( AdditionalMaps != null )
      {
        foreach ( var map in AdditionalMaps )
        {
          RemapCharsetIndexAfterInsert( map, Index );
        }
      }
      foreach ( var entityType in EntityTypes )
      {
        entityType.PreviewCharsetIndex = ShiftIndexAfterInsert( entityType.PreviewCharsetIndex, Index );
      }
      if ( CurrentCharsetIndex >= Index )
      {
        ++CurrentCharsetIndex;
      }
    }



    /// <summary>The per-map removal rule (map + its revision snapshots), public for maps the editor owns privately.</summary>
    public static void RemapCharsetIndexAfterRemoval( Map map, int RemovedIndex )
    {
      map.CharsetIndex = ShiftIndexAfterRemoval( map.CharsetIndex, RemovedIndex );
      foreach ( var revision in map.Revisions )
      {
        if ( revision.Snapshot != null )
        {
          revision.Snapshot.CharsetIndex = ShiftIndexAfterRemoval( revision.Snapshot.CharsetIndex, RemovedIndex );
        }
      }
    }



    /// <summary>The per-map insertion rule (map + its revision snapshots).</summary>
    public static void RemapCharsetIndexAfterInsert( Map map, int InsertedIndex )
    {
      map.CharsetIndex = ShiftIndexAfterInsert( map.CharsetIndex, InsertedIndex );
      foreach ( var revision in map.Revisions )
      {
        if ( revision.Snapshot != null )
        {
          revision.Snapshot.CharsetIndex = ShiftIndexAfterInsert( revision.Snapshot.CharsetIndex, InsertedIndex );
        }
      }
    }



    private static int ShiftIndexAfterRemoval( int Value, int RemovedIndex )
    {
      if ( Value == RemovedIndex )
      {
        return 0;
      }
      if ( Value > RemovedIndex )
      {
        return Value - 1;
      }
      return Value;
    }



    private static int ShiftIndexAfterInsert( int Value, int InsertedIndex )
    {
      return ( Value >= InsertedIndex ) ? Value + 1 : Value;
    }



    /// <summary>
    /// Deep-copies mode, the colors and every palette (no shared Palette
    /// objects — the editor replaces Palettes[0] wholesale per charset).
    /// </summary>
    private static void CopyModeAndColors( CharsetProject From, CharsetProject To )
    {
      To.Mode = From.Mode;
      To.Colors.BackgroundColor = From.Colors.BackgroundColor;
      To.Colors.MultiColor1     = From.Colors.MultiColor1;
      To.Colors.MultiColor2     = From.Colors.MultiColor2;
      To.Colors.BGColor4        = From.Colors.BGColor4;
      To.Colors.CustomColor     = From.Colors.CustomColor;
      To.Colors.Palettes.Clear();
      foreach ( var palette in From.Colors.Palettes )
      {
        To.Colors.Palettes.Add( new Palette( palette ) );
      }
      To.Colors.ActivePalette = From.Colors.ActivePalette;
      To.Colors.PaletteOffset = From.Colors.PaletteOffset;
      To.Colors.PaletteIndexMapping = new List<List<int>>();
      foreach ( var mapping in From.Colors.PaletteIndexMapping )
      {
        To.Colors.PaletteIndexMapping.Add( new List<int>( mapping ) );
      }
      To.Colors.PaletteMappingIndex = From.Colors.PaletteMappingIndex;
    }



    /// <summary>
    /// Load-time fan-out — exactly what the single-charset loader did
    /// (MC1/MC2/BGColor4 only; BackgroundColor and Mode are owned by each
    /// charset's own nested chunks), now for every charset.
    /// </summary>
    public void SyncCharsetColorsFromProject()
    {
      foreach ( var cs in Charsets )
      {
        cs.Charset.Colors.MultiColor1 = MultiColor1;
        cs.Charset.Colors.MultiColor2 = MultiColor2;
        cs.Charset.Colors.BGColor4    = BGColor4;
      }
    }



    /// <summary>Sets the project background color and mirrors it into every charset.</summary>
    public void SetAllCharsetsBackgroundColor( int Color )
    {
      BackgroundColor = Color;
      foreach ( var cs in Charsets )
      {
        cs.Charset.Colors.BackgroundColor = Color;
      }
    }



    /// <summary>Sets every charset to one text-char mode (see MapCharset.SetMode) - the pre-version-7 load migration.</summary>
    public void SetAllCharsetsMode( TextCharMode CharMode )
    {
      foreach ( var cs in Charsets )
      {
        cs.SetMode( CharMode );
      }
    }



    // ---- MAP_TILE chunk helpers, shared by charset 0 (inside MAP_PROJECT_DATA),
    // charsets >= 1 (inside their MAP_CHARSET_ENTRY) and MapCharset.CloneTile.
    // Layout (unchanged): [string Name][i32 W][i32 H][(u8 char,u8 color) x W*H]
    // [u8 Passable][u8 NotExportedOnMap][i32 GroupId] — the last three are
    // read guarded (older files stop after the characters).
    private static GR.IO.FileChunk BuildTileChunk( Tile tile )
    {
      GR.IO.FileChunk chunkTile = new GR.IO.FileChunk( FileChunkConstants.MAP_TILE );

      chunkTile.AppendString( tile.Name );
      chunkTile.AppendI32( tile.Chars.Width );
      chunkTile.AppendI32( tile.Chars.Height );
      for ( int j = 0; j < tile.Chars.Height; ++j )
      {
        for ( int i = 0; i < tile.Chars.Width; ++i )
        {
          TileChar    tChar = tile.Chars[i, j];
          chunkTile.AppendU8( tChar.Character );
          chunkTile.AppendU8( tChar.Color );
        }
      }
      chunkTile.AppendU8( tile.Passable ? (byte)1 : (byte)0 );
      chunkTile.AppendU8( tile.NotExportedOnMap ? (byte)1 : (byte)0 );
      chunkTile.AppendI32( tile.GroupId );
      return chunkTile;
    }



    private static Tile ReadTileChunk( GR.IO.MemoryReader Reader )
    {
      Tile tile = new Tile();
      tile.Name = Reader.ReadString();

      int w = Reader.ReadInt32();
      int h = Reader.ReadInt32();

      tile.Chars.Resize( w, h );
      for ( int j = 0; j < tile.Chars.Height; ++j )
      {
        for ( int i = 0; i < tile.Chars.Width; ++i )
        {
          tile.Chars[i, j].Character = Reader.ReadUInt8();
          tile.Chars[i, j].Color = Reader.ReadUInt8();
        }
      }
      if ( Reader.Position < Reader.Size )
      {
        tile.Passable = ( Reader.ReadUInt8() != 0 );
      }
      if ( Reader.Position < Reader.Size )
      {
        tile.NotExportedOnMap = ( Reader.ReadUInt8() != 0 );
      }
      if ( Reader.Position < Reader.Size )
      {
        tile.GroupId = Reader.ReadInt32();
      }
      return tile;
    }



    /// <summary>
    /// MAP_PROJECT_INFO's version. 7 = modes are per charset: a file below 7
    /// gets the project mode stamped into every charset ONCE on load (what the
    /// editor did on every load before), see ReadFromBuffer.
    /// </summary>
    public const uint PROJECT_INFO_VERSION = 7;



    public GR.Memory.ByteBuffer SaveToBuffer()
    {
      GR.Memory.ByteBuffer projectFile = new GR.Memory.ByteBuffer();

      GR.IO.FileChunk chunkProjectInfo = new GR.IO.FileChunk( FileChunkConstants.MAP_PROJECT_INFO );
      // version
      chunkProjectInfo.AppendU32( PROJECT_INFO_VERSION );
      chunkProjectInfo.AppendString( ExternalCharset );
      chunkProjectInfo.AppendI32( ShowGrid ? 1 : 0 );
      // Charset 0's right-click tile name in its historical slot (old builds
      // keep reading it here; new builds prefer MAP_CHARSET_META).
      chunkProjectInfo.AppendString( Charsets[0].RightClickAction ?? "" );
      chunkProjectInfo.AppendI32( KeepCharacterAspectRatio ? 1 : 0 );
      chunkProjectInfo.AppendI32( CharactersPerRow );
      chunkProjectInfo.AppendI32( CharacterEditorMode );
      chunkProjectInfo.AppendI32( ColorSwatchSize );
      chunkProjectInfo.AppendI32( ShowCharacterListGrid ? 1 : 0 );
      // Appended without a version bump — readers use a position check to
      // tell old files (no value) from new (value present). See the load
      // side at the bottom of MAP_PROJECT_INFO's case.
      chunkProjectInfo.AppendI32( CurrentMapIndex );
      // Shift-click "blank" tile + color, also appended.
      chunkProjectInfo.AppendString( Charsets[0].ShiftClickBlankTile ?? "" );
      chunkProjectInfo.AppendI32( ShiftClickBlankColor );
      // Grid opacity (0..100). Append-only.
      chunkProjectInfo.AppendI32( GridOpacity );
      // Auto-tiling toggle state (per-project). Append-only — old
      // files without this byte fall through to the default false on
      // load.
      chunkProjectInfo.AppendU8( AutoTiling ? (byte)1 : (byte)0 );
      // Map Strings preview font path. Append-only; old files fall through
      // to the default empty string (preview renders from project charset).
      chunkProjectInfo.AppendString( MapStringsPreviewFontPath ?? "" );
      // Map Strings preview charset offsets (lowercase / uppercase / digits).
      // Append-only; old files fall through to the field defaults (1, 1, 48).
      chunkProjectInfo.AppendI32( MapStringsLowercaseIndex );
      chunkProjectInfo.AppendI32( MapStringsUppercaseIndex );
      chunkProjectInfo.AppendI32( MapStringsNumbersIndex );
      // Map Strings text-area width (default 40). Used at export time to
      // compute leading-space padding for centered / right-justified lines.
      chunkProjectInfo.AppendI32( MapStringsTextAreaWidth );
      // Last-selected inner tab index. Append-only; older readers stop
      // before this and the field falls through to its default (0 = the
      // Map tab).
      chunkProjectInfo.AppendI32( LastSelectedTabIndex );
      // Index of the map that should be treated as the level's starting
      // map at runtime. Append-only; old files default to 0 (first map).
      chunkProjectInfo.AppendI32( StartMapIndex );
      // "Lock placement color" toggle (per-project). Append-only U8 — same
      // mechanism as AutoTiling above; old files without this byte fall
      // through to the default false on load.
      chunkProjectInfo.AppendU8( LockTilePlacementColor ? (byte)1 : (byte)0 );
      // Map Strings scratch text. Append-only string; old files without it
      // fall through to the default empty string on load.
      chunkProjectInfo.AppendString( MapStringsScratchText ?? "" );
      // Sprites panel: sprite project path + selected animation id. Append-only;
      // old files without these fall through to the defaults ("" / -1) on load.
      chunkProjectInfo.AppendString( SpriteProjectFilename ?? "" );
      chunkProjectInfo.AppendI32( SelectedSpriteAnimID );
      // Fullscreen preview: reserved top UI rows. Append-only; old files
      // without it fall through to the default 0 on load.
      chunkProjectInfo.AppendI32( FullscreenReservedTopLines );
      // Sprites panel "Show sprites" toggle. Append-only; old files
      // default to true (shown).
      chunkProjectInfo.AppendU8( ShowMapSprites ? (byte)1 : (byte)0 );
      // Map-bounds overlay opacity (0..100, shown while the grid is off).
      // Append-only; old files fall through to the field default.
      chunkProjectInfo.AppendI32( MapBoundsOpacity );
      // Map memo font pick. Append-only; old files keep the defaults.
      chunkProjectInfo.AppendString( MemoFontFamily ?? "" );
      chunkProjectInfo.AppendI32( MemoFontSize );
      // Map memo popup window geometry. Append-only.
      chunkProjectInfo.AppendString( MemoWindowPlacement ?? "" );
      // Character Set tab selection + "follow the current map" toggle.
      // Append-only; old files keep the defaults (0 / true).
      chunkProjectInfo.AppendI32( CurrentCharsetIndex );
      chunkProjectInfo.AppendU8( CharsetTabFollowsMap ? (byte)1 : (byte)0 );
      // Character Set tab: the character list's height (splitter), added
      // later - append-only; old files keep the default -1.
      chunkProjectInfo.AppendI32( CharacterListHeightPermille );
      projectFile.Append( chunkProjectInfo.ToBuffer() );

      // Per-project CRT display filters. Written only once the editor has
      // established the pipeline (null = never seeded — keep the file
      // unchanged so older data stays byte-identical). Unknown chunk to
      // older builds — they skip it.
      if ( DisplayFilterData != null )
      {
        GR.IO.FileChunk chunkDisplayFilters = new GR.IO.FileChunk( FileChunkConstants.MAP_DISPLAY_FILTERS );
        chunkDisplayFilters.AppendU8( DisplayFiltersEnabled ? (byte)1 : (byte)0 );
        chunkDisplayFilters.Append( DisplayFilterData );
        projectFile.Append( chunkDisplayFilters.ToBuffer() );
      }

      // Outline paint-mode tool settings — optional chunk, older builds
      // skip it; a missing chunk on load keeps the class defaults.
      {
        var chunkOutlineTools = new GR.IO.FileChunk( FileChunkConstants.MAP_OUTLINE_TOOL_SETTINGS );
        chunkOutlineTools.AppendI32( OutlineToolSettings.BrushSize );
        chunkOutlineTools.AppendI32( OutlineToolSettings.EraserSize );
        chunkOutlineTools.AppendI32( OutlineToolSettings.ShapeBorderSize );
        chunkOutlineTools.AppendI32( OutlineToolSettings.StampScale );
        chunkOutlineTools.AppendString( OutlineToolSettings.TextFontFamily ?? "" );
        chunkOutlineTools.AppendI32( OutlineToolSettings.TextFontSize );
        chunkOutlineTools.AppendU8( (byte)( OutlineToolSettings.TextFontBold ? 1 : 0 ) );
        chunkOutlineTools.AppendU8( (byte)( OutlineToolSettings.TextFontItalic ? 1 : 0 ) );
        chunkOutlineTools.AppendU32( OutlineToolSettings.InkColorARGB );
        chunkOutlineTools.AppendU32( OutlineToolSettings.FillColorARGB );
        chunkOutlineTools.AppendI32( OutlineToolSettings.ExtendStep );
        chunkOutlineTools.AppendI32( OutlineToolSettings.RecentColorsARGB.Count );
        foreach ( var recentColor in OutlineToolSettings.RecentColorsARGB )
        {
          chunkOutlineTools.AppendU32( recentColor );
        }
        // Pen (Wacom) settings — appended AFTER the variable-length recent-colors
        // list; older readers stop at the colors and keep the class defaults.
        // Floats go out as scaled ints (the chunk writer has no float append).
        // PenButtonBindings is a trailing length-prefixed list and MUST stay last.
        chunkOutlineTools.AppendU8( (byte)( OutlineToolSettings.PenPressureEnabled ? 1 : 0 ) );
        chunkOutlineTools.AppendI32( OutlineToolSettings.PenPressureTarget );
        chunkOutlineTools.AppendI32( (int)Math.Round( OutlineToolSettings.PenPressureGamma * 100 ) );
        chunkOutlineTools.AppendI32( (int)Math.Round( OutlineToolSettings.PenMinWidth * 10 ) );
        chunkOutlineTools.AppendI32( (int)Math.Round( OutlineToolSettings.PenMinAlpha * 100 ) );
        chunkOutlineTools.AppendU8( (byte)( OutlineToolSettings.PenFlipEraser ? 1 : 0 ) );
        chunkOutlineTools.AppendI32( OutlineToolSettings.PenCursorIndex );
        chunkOutlineTools.AppendI32( OutlineToolSettings.PenButtonBindings.Count );
        foreach ( var binding in OutlineToolSettings.PenButtonBindings )
        {
          chunkOutlineTools.AppendI32( binding );
        }
        // Text object spacing defaults — appended AFTER the bindings list
        // (the list is length-prefixed, so trailing fields read fine; older
        // readers stop at the bindings and keep the class defaults).
        chunkOutlineTools.AppendI32( (int)Math.Round( OutlineToolSettings.TextCharSpacing * 10 ) );
        chunkOutlineTools.AppendI32( (int)Math.Round( OutlineToolSettings.TextLineSpacing * 10 ) );
        // Grid overlay settings — appended after the spacings (guarded reads;
        // older readers stop earlier and keep the class defaults).
        chunkOutlineTools.AppendU8( (byte)( OutlineToolSettings.GridVisible ? 1 : 0 ) );
        chunkOutlineTools.AppendI32( OutlineToolSettings.GridSize );
        chunkOutlineTools.AppendU8( (byte)( OutlineToolSettings.SnapTextToGrid ? 1 : 0 ) );
        projectFile.Append( chunkOutlineTools.ToBuffer() );
      }

      // Charset 0 stays in the legacy MAP_CHARSET chunk (byte-identical to
      // single-charset files); its tiles stay inside MAP_PROJECT_DATA below.
      GR.IO.FileChunk chunkCharset = new GR.IO.FileChunk( FileChunkConstants.MAP_CHARSET );
      chunkCharset.Append( Charsets[0].Charset.SaveToBuffer() );
      projectFile.Append( chunkCharset.ToBuffer() );

      // Per-charset metadata, one chunk per charset INCLUDING index 0. Old
      // builds skip the unknown chunk; a file without META for index 0 is a
      // legacy file and migrates the project-level fields on load.
      for ( int ci = 0; ci < Charsets.Count; ++ci )
      {
        var cs = Charsets[ci];
        GR.IO.FileChunk chunkMeta = new GR.IO.FileChunk( FileChunkConstants.MAP_CHARSET_META );
        chunkMeta.AppendI32( ci );
        chunkMeta.AppendString( cs.DisplayName ?? "" );
        chunkMeta.AppendString( cs.ExportName ?? "" );
        chunkMeta.AppendU8( cs.ExportEnabled ? (byte)1 : (byte)0 );
        chunkMeta.AppendString( cs.RightClickAction ?? "" );
        chunkMeta.AppendString( cs.ShiftClickBlankTile ?? "" );
        // Entity tiles of this charset (appended later; older readers stop
        // before them): count, then (entity type ID, tile index) pairs in ID
        // order so a re-save is byte-identical.
        var entityTypeIds = new List<int>( cs.EntityTiles.Keys );
        entityTypeIds.Sort();
        chunkMeta.AppendI32( entityTypeIds.Count );
        foreach ( int typeId in entityTypeIds )
        {
          chunkMeta.AppendI32( typeId );
          chunkMeta.AppendI32( cs.EntityTiles[typeId] );
        }
        // Standalone flag (appended later; older readers stop before it).
        chunkMeta.AppendU8( cs.Standalone ? (byte)1 : (byte)0 );
        projectFile.Append( chunkMeta.ToBuffer() );
      }

      GR.IO.FileChunk chunkProjectData = new GR.IO.FileChunk( FileChunkConstants.MAP_PROJECT_DATA );

      GR.IO.FileChunk chunkMCData = new GR.IO.FileChunk( FileChunkConstants.MULTICOLOR_DATA );
      chunkMCData.AppendU8( (byte)Mode );
      chunkMCData.AppendU8( (byte)BackgroundColor );
      chunkMCData.AppendU8( (byte)MultiColor1 );
      chunkMCData.AppendU8( (byte)MultiColor2 );
      chunkMCData.AppendU8( (byte)BGColor4 );
      chunkProjectData.Append( chunkMCData.ToBuffer() );

      foreach ( var markerType in MarkerTypes )
      {
        GR.IO.FileChunk chunkMarkerType = new GR.IO.FileChunk( FileChunkConstants.MAP_MARKER_TYPES );
        chunkMarkerType.AppendI32( markerType.ID );
        chunkMarkerType.AppendString( markerType.Name );
        chunkMarkerType.AppendI32( markerType.Color );
        chunkMarkerType.AppendString( markerType.ExportSymbol ?? "" );
        chunkMarkerType.AppendU8( (byte)markerType.TagID );
        // Appended for Description — editor-only free-form text. Forward-
        // compat: older readers stop after TagID and leave the default "".
        chunkMarkerType.AppendString( markerType.Description ?? "" );
        chunkProjectData.Append( chunkMarkerType.ToBuffer() );
      }

      foreach ( var property in EntityProperties )
      {
        GR.IO.FileChunk chunkProperty = new GR.IO.FileChunk( FileChunkConstants.MAP_ENTITY_PROPERTY );
        chunkProperty.AppendI32( property.ID );
        chunkProperty.AppendU8( (byte)property.Kind );
        Util.AppendStringUTF8( chunkProperty, property.Name ?? "" );
        Util.AppendStringUTF8( chunkProperty, property.ExportSymbol ?? "" );
        Util.AppendStringUTF8( chunkProperty, property.Description ?? "" );
        // New fields go AFTER Description, read with a position guard.
        chunkProjectData.Append( chunkProperty.ToBuffer() );
      }

      foreach ( var entityType in EntityTypes )
      {
        GR.IO.FileChunk chunkEntityType = new GR.IO.FileChunk( FileChunkConstants.MAP_ENTITY_TYPES );
        chunkEntityType.AppendI32( entityType.ID );
        chunkEntityType.AppendString( entityType.Name );
        chunkEntityType.AppendString( entityType.ExportSymbol ?? "" );
        // The single tile number older builds know: the type's tile in its
        // preview charset. New builds read the per-charset tiles from each
        // charset's META chunk and only use this to migrate older files.
        chunkEntityType.AppendI32( CharsetAt( entityType.PreviewCharsetIndex ).EntityTileOf( entityType ) );
        chunkEntityType.AppendU8( (byte)entityType.TagID );
        // Appended for PreviewCharsetIndex — editor preview only, never
        // exported. Older readers stop after TagID and keep the default 0.
        chunkEntityType.AppendU8( (byte)Math.Max( 0, Math.Min( 255, entityType.PreviewCharsetIndex ) ) );
        // Appended for the archetype property values: a count, then
        // (property ID, value) pairs in ID order. Older readers stop before it.
        var valueIds = new List<int>( entityType.PropertyValues.Keys );
        valueIds.Sort();
        chunkEntityType.AppendI32( valueIds.Count );
        foreach ( int propertyId in valueIds )
        {
          chunkEntityType.AppendI32( propertyId );
          chunkEntityType.AppendI32( entityType.PropertyValues[propertyId] );
        }
        chunkProjectData.Append( chunkEntityType.ToBuffer() );
      }

      foreach ( var ms in MapStrings )
      {
        GR.IO.FileChunk chunkMapString = new GR.IO.FileChunk( FileChunkConstants.MAP_STRING );
        chunkMapString.AppendString( ms.Label ?? "" );
        chunkMapString.AppendU8( ms.ClearTextAreaAtEnd ? (byte)1 : (byte)0 );
        for ( int i = 0; i < 4; ++i )
        {
          var line = ms.Lines[i] ?? new MapStringLine();
          chunkMapString.AppendString( line.Text ?? "" );
          chunkMapString.AppendU8( line.Terminator );
          // Per-line control code (line color byte). Appended; old project
          // files that lack this byte fall through to the default of $01
          // (white) on load.
          chunkMapString.AppendU8( line.ControlCode );
          // Per-line justification (Left=0 / Center=1 / Right=2). Appended.
          chunkMapString.AppendU8( line.Justification );
        }
        // Per-string numeric ID. Appended; old project files that lack
        // this byte fall through to the default of 0 on load.
        chunkMapString.AppendU8( ms.StringID );
        // Line 4 (the 5th line) was added AFTER StringID for forward-compat —
        // older project files end at StringID, and the reader's position
        // guards default these fields when absent. Order: Text / Terminator
        // / ControlCode / Justification, matching the lines 0-3 layout above.
        {
          var line4 = ms.Lines[4] ?? new MapStringLine();
          chunkMapString.AppendString( line4.Text ?? "" );
          chunkMapString.AppendU8( line4.Terminator );
          chunkMapString.AppendU8( line4.ControlCode );
          chunkMapString.AppendU8( line4.Justification );
        }
        chunkProjectData.Append( chunkMapString.ToBuffer() );
      }

      // Custom text exports, one chunk each in list order. Written here, inside
      // MAP_PROJECT_DATA, so the export-settings chunk stays the file's last
      // chunk. No definitions = no chunks (a file without them is byte-identical
      // to one saved before the feature). Strings are UTF-8 with a byte-length
      // prefix - templates may hold any character.
      foreach ( var export in CustomExports )
      {
        GR.IO.FileChunk chunkExport = new GR.IO.FileChunk( FileChunkConstants.MAP_CUSTOM_EXPORT );
        chunkExport.AppendI32( export.ID );
        chunkExport.AppendU8( export.Active ? (byte)1 : (byte)0 );
        Util.AppendStringUTF8( chunkExport, export.Name );
        Util.AppendStringUTF8( chunkExport, export.Directory );
        Util.AppendStringUTF8( chunkExport, export.FileName );
        Util.AppendStringUTF8( chunkExport, export.Description );
        Util.AppendStringUTF8( chunkExport, export.Content );
        // New fields go AFTER Content, read with a position guard.
        chunkProjectData.Append( chunkExport.ToBuffer() );
      }

      // Charset 0's tiles keep their historical place inside MAP_PROJECT_DATA.
      foreach ( Tile tile in Charsets[0].Tiles )
      {
        chunkProjectData.Append( BuildTileChunk( tile ).ToBuffer() );
      }
      foreach ( Map map in Maps )
      {
        // Top-level project save includes per-map revision history. Snapshot
        // chunks recurse with IncludeRevisions=false so revisions don't
        // nest inside revisions.
        chunkProjectData.Append( BuildMapChunk( map, IncludeRevisions: true ).ToBuffer() );
      }

      projectFile.Append( chunkProjectData.ToBuffer() );

      // Charsets 1..N-1: one container each with its index, its nested
      // charset image and its tiles (same MAP_TILE layout as charset 0's).
      for ( int ci = 1; ci < Charsets.Count; ++ci )
      {
        var cs = Charsets[ci];
        GR.IO.FileChunk chunkEntry = new GR.IO.FileChunk( FileChunkConstants.MAP_CHARSET_ENTRY );
        GR.IO.FileChunk chunkEntryInfo = new GR.IO.FileChunk( FileChunkConstants.MAP_CHARSET_ENTRY_INFO );
        chunkEntryInfo.AppendI32( ci );
        chunkEntry.Append( chunkEntryInfo.ToBuffer() );
        GR.IO.FileChunk chunkEntryData = new GR.IO.FileChunk( FileChunkConstants.MAP_CHARSET_ENTRY_DATA );
        chunkEntryData.Append( cs.Charset.SaveToBuffer() );
        chunkEntry.Append( chunkEntryData.ToBuffer() );
        foreach ( Tile tile in cs.Tiles )
        {
          chunkEntry.Append( BuildTileChunk( tile ).ToBuffer() );
        }
        projectFile.Append( chunkEntry.ToBuffer() );
      }

      GR.IO.FileChunk chunkExportSettings = new GR.IO.FileChunk( FileChunkConstants.MAP_PROJECT_EXPORT_SETTINGS );
      chunkExportSettings.AppendU32( 29 );
      chunkExportSettings.AppendI32(Settings.ExportDataIndex );
      chunkExportSettings.AppendI32(Settings.ExportOrientationIndex );
      chunkExportSettings.AppendI32( Settings.ExportMethodIndex );
      chunkExportSettings.AppendI32( Settings.Assembly.PrefixWith ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.Assembly.Prefix ?? "" );
      chunkExportSettings.AppendI32( Settings.Assembly.WrapAt ? 1 : 0 );
      chunkExportSettings.AppendI32( Settings.Assembly.WrapByteCount );
      chunkExportSettings.AppendI32( Settings.Assembly.ExportHex ? 1 : 0 );
      chunkExportSettings.AppendI32( Settings.Assembly.VariableNameLabelPrefixEnabled ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.Assembly.VariableNameLabelPrefix ?? "" );
      chunkExportSettings.AppendI32( Settings.Assembly.IncludeSemicolonAfterSimpleLabels ? 1 : 0 );
      chunkExportSettings.AppendI32( Settings.Assembly.MapSizeCommentEnabled ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.Assembly.CommentChars ?? "" );
      chunkExportSettings.AppendI32( Settings.Assembly.EmptyTileCompressionEnabled ? 1 : 0 );
      chunkExportSettings.AppendI32( Settings.Assembly.EmptyTileIndex );
      chunkExportSettings.AppendI32( Settings.Assembly.SaveOnExport ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.Assembly.ExportDirectory ?? "" );
      chunkExportSettings.AppendString( Settings.Assembly.ExportFilename ?? "" );
      chunkExportSettings.AppendI32( Settings.Binary.PrefixLoadAddress ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.Binary.PrefixLoadAddressHex ?? "" );
      chunkExportSettings.AppendI32( Settings.CharsetBinary.PrefixLoadAddress ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.CharsetBinary.PrefixLoadAddressHex ?? "" );
      chunkExportSettings.AppendString( Settings.CharsetProject.TargetFilename ?? "" );
      chunkExportSettings.AppendString( Settings.Charscreen.TargetFilename ?? "" );
      chunkExportSettings.AppendI32( Settings.Assembly.ExportTilesetColors ? 1 : 0 );
      chunkExportSettings.AppendI32( Settings.Assembly.ExportMapColors ? 1 : 0 );
      chunkExportSettings.AppendI32( Settings.Assembly.AddFilenamespace ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.Assembly.Filenamespace ?? "" );
      chunkExportSettings.AppendI32( Settings.Assembly.WrapMapData ? 1 : 0 );
      chunkExportSettings.AppendI32( Settings.Assembly.ExportCharset ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.Assembly.CharsetExportDirectory ?? "" );
      chunkExportSettings.AppendString( Settings.Assembly.CharsetExportFilename ?? "" );
      chunkExportSettings.AppendI32( Settings.Assembly.AlwaysOverwrite ? 1 : 0 );
      chunkExportSettings.AppendI32( Settings.Assembly.ExportMapAsCharAndColors ? 1 : 0 );
      chunkExportSettings.AppendI32( Settings.Assembly.ExportPassableBitfields ? 1 : 0 );
      chunkExportSettings.AppendI32( Settings.Assembly.ExportPassableBitfieldsAsBinary ? 1 : 0 );
      chunkExportSettings.AppendI32( DesignerBackgroundColor );
      chunkExportSettings.AppendI32( Settings.Assembly.ExportMarkers ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.Assembly.PrefixCode ?? "" ); // Added new field
      // version 16: game binary settings
      chunkExportSettings.AppendI32( Settings.GameBinary.ExportMarkers ? 1 : 0 );
      chunkExportSettings.AppendI32( Settings.GameBinary.ExportColors ? 1 : 0 );
      chunkExportSettings.AppendI32( Settings.GameBinary.ExportPassableBits ? 1 : 0 );
      chunkExportSettings.AppendI32( Settings.GameBinary.PrefixLoadAddress ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.GameBinary.PrefixLoadAddressHex ?? "" );
      chunkExportSettings.AppendI32( Settings.GameBinary.SaveOnExport ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.GameBinary.ExportDirectory ?? "" );
      chunkExportSettings.AppendString( Settings.GameBinary.ExportFilename ?? "" );
      // version 17: (retired) absolute base address. The feature is gone — the
      // game binary export is always file-relative now — but the two slots are
      // still written (0 / "") so the chunk's sequential layout is unchanged and
      // both older and newer builds keep loading these project files.
      chunkExportSettings.AppendI32( 0 );
      chunkExportSettings.AppendString( "" );
      // version 18: game binary per-method charset export + .def sidecar toggle
      chunkExportSettings.AppendI32( Settings.GameBinary.ExportCharset ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.GameBinary.CharsetExportDirectory ?? "" );
      chunkExportSettings.AppendString( Settings.GameBinary.CharsetExportFilename ?? "" );
      chunkExportSettings.AppendI32( Settings.GameBinary.CharsetPrefixLoadAddress ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.GameBinary.CharsetPrefixLoadAddressHex ?? "" );
      chunkExportSettings.AppendI32( Settings.GameBinary.GenerateDefFile ? 1 : 0 );
      // version 19: header-constants sidecar toggle (map_header.asm)
      chunkExportSettings.AppendI32( Settings.GameBinary.ExportHeaderAsm ? 1 : 0 );
      // version 20: optional directory override for map_header.asm
      chunkExportSettings.AppendString( Settings.GameBinary.HeaderAsmDirectory ?? "" );
      // version 21: header-asm filename + marker-labels sidecar
      chunkExportSettings.AppendString( Settings.GameBinary.HeaderAsmFilename ?? "map_header.asm" );
      chunkExportSettings.AppendI32( Settings.GameBinary.ExportMarkerLabels ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.GameBinary.MarkerLabelsDirectory ?? "" );
      chunkExportSettings.AppendString( Settings.GameBinary.MarkerLabelsFilename ?? "map_markers.asm" );
      // version 22: per-sidecar user-supplied prefix text
      chunkExportSettings.AppendString( Settings.GameBinary.HeaderAsmPrefix ?? "" );
      chunkExportSettings.AppendString( Settings.GameBinary.MarkerLabelsPrefix ?? "" );
      // version 23: entity-labels sidecar
      chunkExportSettings.AppendI32( Settings.GameBinary.ExportEntityLabels ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.GameBinary.EntityLabelsDirectory ?? "" );
      chunkExportSettings.AppendString( Settings.GameBinary.EntityLabelsFilename ?? "map_entities.asm" );
      chunkExportSettings.AppendString( Settings.GameBinary.EntityLabelsPrefix ?? "" );
      // version 24: map-strings sidecar
      chunkExportSettings.AppendI32( Settings.GameBinary.ExportMapStrings ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.GameBinary.MapStringsDirectory ?? "" );
      chunkExportSettings.AppendString( Settings.GameBinary.MapStringsFilename ?? "map_strings.asm" );
      chunkExportSettings.AppendString( Settings.GameBinary.MapStringsPrefix ?? "" );
      // True ARGB designer canvas color. Appended at the end of the chunk
      // (no version bump per the project's append-only convention). Older
      // readers stop here and use the legacy palette-index field above.
      // We still write the legacy field a few lines up so old apps keep
      // loading the project with a sensible (palette-quantised) color.
      chunkExportSettings.AppendU32( DesignerBackgroundColorARGB );
      // version 25: max export size warning. Appended AFTER the position-checked
      // ARGB tail above on purpose — older builds read that tail by a bare length
      // check, so keeping it physically last for them means they still pick up
      // the ARGB correctly and simply ignore these trailing bytes.
      chunkExportSettings.AppendI32( Settings.GameBinary.MaxExportSizeEnabled ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.GameBinary.MaxExportSizeText ?? "" );
      // version 26: optional post-export compression (Compress map)
      chunkExportSettings.AppendI32( Settings.GameBinary.CompressMap ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.GameBinary.Compressor ?? "ZX0" );
      chunkExportSettings.AppendString( Settings.GameBinary.CompressFilename ?? "" );
      // version 27: compressed-map output directory
      chunkExportSettings.AppendString( Settings.GameBinary.CompressDirectory ?? "" );
      // version 28: override compressed-map load address (--relocate-origin)
      chunkExportSettings.AppendI32( Settings.GameBinary.OverrideLoadAddress ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.GameBinary.OverrideLoadAddressHex ?? "" );
      // version 29: charset-labels and map-labels sidecars
      chunkExportSettings.AppendI32( Settings.GameBinary.ExportCharsetLabels ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.GameBinary.CharsetLabelsFilename ?? "" );
      chunkExportSettings.AppendString( Settings.GameBinary.CharsetLabelsPrefix ?? "" );
      chunkExportSettings.AppendI32( Settings.GameBinary.ExportMapLabels ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.GameBinary.MapLabelsFilename ?? "" );
      chunkExportSettings.AppendString( Settings.GameBinary.MapLabelsPrefix ?? "" );
      // per-map export: charset file name pattern (appended, guarded read)
      chunkExportSettings.AppendString( Settings.GameBinary.CharsetFilenamePattern ?? "" );
      // charset compression (appended, guarded read)
      chunkExportSettings.AppendI32( Settings.GameBinary.CompressCharsets ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.GameBinary.CharsetCompressor ?? "ZX0" );
      chunkExportSettings.AppendI32( Settings.GameBinary.CharsetOverrideLoadAddress ? 1 : 0 );
      chunkExportSettings.AppendString( Settings.GameBinary.CharsetOverrideLoadAddressHex ?? "" );
      chunkExportSettings.AppendString( Settings.GameBinary.CharsetCompressFilename ?? "" );
      projectFile.Append( chunkExportSettings.ToBuffer() );
      return projectFile;
    }



    public bool ReadFromBuffer( GR.Memory.ByteBuffer ProjectFile )
    {
      if ( ProjectFile == null )
      {
        return false;
      }

      // Always start from exactly one default charset slot (keeping slot 0's
      // objects alive — the editor binds them), so a reused instance can
      // never concatenate tiles or keep charsets from a previous file.
      ResetCharsetsToSingleDefault();
      string legacyRightClickAction    = "";
      string legacyShiftClickBlankTile = "";
      var    charsetMetaSeen           = new HashSet<int>();
      // MAP_PROJECT_INFO's version (0 without the chunk): below 7 the charset
      // modes are stamped from the project mode in the post-pass.
      uint   projectInfoVersion        = 0;
      // Charsets whose META carried entity tiles, and each type's single
      // pre-per-charset tile number (the migration source for the others).
      var    entityTilesSeen           = new HashSet<int>();
      var    legacyEntityTiles         = new Dictionary<EntityType, int>();

      GR.IO.MemoryReader    memReader = new GR.IO.MemoryReader( ProjectFile );

      GR.IO.FileChunk chunk = new GR.IO.FileChunk();

      string importedCharSet = "";
      while ( chunk.ReadFromStream( memReader ) )
      {
        GR.IO.MemoryReader chunkReader = chunk.MemoryReader();
        switch ( chunk.Type )
        {
          case FileChunkConstants.MAP_PROJECT_INFO:
            {
              uint version  = chunkReader.ReadUInt32();
              projectInfoVersion = version;
              importedCharSet = chunkReader.ReadString();

              ShowGrid = ( chunkReader.ReadInt32() == 1 );
              if ( version >= 1 )
              {
                legacyRightClickAction = chunkReader.ReadString();
              }
              if ( version >= 2 )
              {
                KeepCharacterAspectRatio = ( chunkReader.ReadInt32() == 1 );
              }
              if ( version >= 3 )
              {
                CharactersPerRow = chunkReader.ReadInt32();
              }
              if ( version >= 4 )
              {
                CharacterEditorMode = chunkReader.ReadInt32();
              }
              else
              {
                CharacterEditorMode = 1;
              }
              if ( version >= 5 )
              {
                ColorSwatchSize = chunkReader.ReadInt32();
                if ( ColorSwatchSize < 1 )
                {
                  ColorSwatchSize = 16;
                }
              }
              if ( version >= 6 )
              {
                ShowCharacterListGrid = ( chunkReader.ReadInt32() == 1 );
              }
              // Optional appended field — old files just leave it at -1
              // (the constructor default), which means "pick the first map."
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                CurrentMapIndex = chunkReader.ReadInt32();
              }
              // Shift-click blank-tile name + blank-color index. Both are
              // optional appendages; if either is missing, defaults stick.
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                legacyShiftClickBlankTile = chunkReader.ReadString();
              }
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                ShiftClickBlankColor = chunkReader.ReadInt32();
                if ( ShiftClickBlankColor < 0 || ShiftClickBlankColor > 15 )
                {
                  ShiftClickBlankColor = 0;
                }
              }
              // Optional appended Grid opacity. Old files leave it at the
              // default of 100 (fully opaque, matches the legacy behaviour
              // before this slider existed).
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                GridOpacity = chunkReader.ReadInt32();
                if ( GridOpacity < 0 )   GridOpacity = 0;
                if ( GridOpacity > 100 ) GridOpacity = 100;
              }
              // Optional appended AutoTiling toggle. Old files default
              // to false (toggle off) — same as the field's initializer.
              if ( chunkReader.Size - chunkReader.Position >= 1 )
              {
                AutoTiling = ( chunkReader.ReadUInt8() != 0 );
              }
              // Optional Map Strings preview font path. ReadString on a
              // truncated stream is safer than guessing a length, so guard
              // with a position check first. Empty string is the default.
              if ( chunkReader.Size - chunkReader.Position >= 1 )
              {
                MapStringsPreviewFontPath = chunkReader.ReadString();
              }
              // Optional Map Strings preview charset offsets. Read all 3
              // together — if any are missing, we keep all field defaults
              // rather than partially overwriting.
              if ( chunkReader.Size - chunkReader.Position >= 12 )
              {
                MapStringsLowercaseIndex = chunkReader.ReadInt32();
                MapStringsUppercaseIndex = chunkReader.ReadInt32();
                MapStringsNumbersIndex   = chunkReader.ReadInt32();
                if ( MapStringsLowercaseIndex < 0 ) MapStringsLowercaseIndex = 0;
                if ( MapStringsLowercaseIndex > 255 ) MapStringsLowercaseIndex = 255;
                if ( MapStringsUppercaseIndex < 0 ) MapStringsUppercaseIndex = 0;
                if ( MapStringsUppercaseIndex > 255 ) MapStringsUppercaseIndex = 255;
                if ( MapStringsNumbersIndex < 0 ) MapStringsNumbersIndex = 0;
                if ( MapStringsNumbersIndex > 255 ) MapStringsNumbersIndex = 255;
              }
              // Optional Map Strings text-area width (append-only; default 40).
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                MapStringsTextAreaWidth = chunkReader.ReadInt32();
                if ( MapStringsTextAreaWidth < 1 )    MapStringsTextAreaWidth = 1;
                if ( MapStringsTextAreaWidth > 255 )  MapStringsTextAreaWidth = 255;
              }
              // Optional last-selected tab index (append-only; default 0).
              // Out-of-range values are clamped at the editor side, where
              // the live tab count is known.
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                LastSelectedTabIndex = chunkReader.ReadInt32();
                if ( LastSelectedTabIndex < 0 ) LastSelectedTabIndex = 0;
              }
              // Optional starting-map index (append-only; default 0 = the
              // first map). Clamped to 0 here; upper bound is clamped at
              // the editor side, where the live map count is known.
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                StartMapIndex = chunkReader.ReadInt32();
                if ( StartMapIndex < 0 ) StartMapIndex = 0;
              }
              // Optional "lock placement color" toggle (append-only; default
              // false). Same mechanism as the AutoTiling byte above.
              if ( chunkReader.Size - chunkReader.Position >= 1 )
              {
                LockTilePlacementColor = ( chunkReader.ReadUInt8() != 0 );
              }
              // Optional Map Strings scratch text (append-only; default empty).
              if ( chunkReader.Size - chunkReader.Position >= 1 )
              {
                MapStringsScratchText = chunkReader.ReadString();
              }
              // Sprites panel: sprite project path + selected animation id
              // (append-only; defaults "" / -1 for old files).
              if ( chunkReader.Size - chunkReader.Position >= 1 )
              {
                SpriteProjectFilename = chunkReader.ReadString();
              }
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                SelectedSpriteAnimID = chunkReader.ReadInt32();
              }
              // Fullscreen preview reserved top rows (append-only; default
              // 0 for old files). Clamped — corrupt values must not push
              // the map off screen.
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                FullscreenReservedTopLines = Math.Max( 0, Math.Min( 24, chunkReader.ReadInt32() ) );
              }
              // Sprites panel "Show sprites" toggle (append-only; default
              // true for old files).
              if ( chunkReader.Size - chunkReader.Position >= 1 )
              {
                ShowMapSprites = ( chunkReader.ReadUInt8() != 0 );
              }
              // Map-bounds overlay opacity (append-only; default for old
              // files).
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                MapBoundsOpacity = Math.Max( 0, Math.Min( 100, chunkReader.ReadInt32() ) );
              }
              // Map memo font pick (append-only; defaults for old files).
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                MemoFontFamily = chunkReader.ReadString();
              }
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                MemoFontSize = Math.Max( 6, Math.Min( 72, chunkReader.ReadInt32() ) );
              }
              // Map memo popup window geometry (append-only).
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                MemoWindowPlacement = chunkReader.ReadString();
              }
              // Character Set tab selection + follow toggle (append-only; the
              // index is clamped in the post-pass once all charsets are known).
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                CurrentCharsetIndex = Math.Max( 0, chunkReader.ReadInt32() );
              }
              if ( chunkReader.Size - chunkReader.Position >= 1 )
              {
                CharsetTabFollowsMap = ( chunkReader.ReadUInt8() != 0 );
              }
              // Character list height on the Character Set tab (append-only;
              // clamped, a corrupt value must not hide the list).
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                CharacterListHeightPermille = Math.Max( -1, Math.Min( 1000, chunkReader.ReadInt32() ) );
              }
              else
              {
                CharacterListHeightPermille = -1;
              }
            }
            break;
          case FileChunkConstants.MAP_DISPLAY_FILTERS:
            {
              DisplayFiltersEnabled = ( chunkReader.ReadUInt8() != 0 );
              var filterData = new GR.Memory.ByteBuffer();
              if ( chunkReader.Size - chunkReader.Position > 0 )
              {
                chunkReader.ReadBlock( filterData, (uint)( chunkReader.Size - chunkReader.Position ) );
              }
              DisplayFilterData = filterData;
            }
            break;
          case FileChunkConstants.MAP_OUTLINE_TOOL_SETTINGS:
            {
              var tools = new MapOutlineToolSettings();
              tools.BrushSize       = Math.Max( 1, Math.Min( 128, chunkReader.ReadInt32() ) );
              tools.EraserSize      = Math.Max( 1, Math.Min( 128, chunkReader.ReadInt32() ) );
              tools.ShapeBorderSize = Math.Max( 0, Math.Min( 64, chunkReader.ReadInt32() ) );
              tools.StampScale      = Math.Max( 1, Math.Min( 4, chunkReader.ReadInt32() ) );
              tools.TextFontFamily  = chunkReader.ReadString();
              tools.TextFontSize    = Math.Max( 6, Math.Min( 144, chunkReader.ReadInt32() ) );
              tools.TextFontBold    = ( chunkReader.ReadUInt8() != 0 );
              tools.TextFontItalic  = ( chunkReader.ReadUInt8() != 0 );
              tools.InkColorARGB    = chunkReader.ReadUInt32();
              tools.FillColorARGB   = chunkReader.ReadUInt32();
              tools.ExtendStep      = Math.Max( 8, Math.Min( 256, chunkReader.ReadInt32() ) );
              int recentCount = Math.Max( 0, Math.Min( 32, chunkReader.ReadInt32() ) );
              for ( int i = 0; i < recentCount; ++i )
              {
                if ( chunkReader.Size - chunkReader.Position < 4 )
                {
                  break;
                }
                tools.RecentColorsARGB.Add( chunkReader.ReadUInt32() );
              }
              // Pen settings (appended after the recents list) — each guarded so
              // files written before pen support fall back to the class default.
              if ( chunkReader.Size - chunkReader.Position >= 1 )
              {
                tools.PenPressureEnabled = ( chunkReader.ReadUInt8() != 0 );
              }
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                tools.PenPressureTarget = Math.Max( 0, Math.Min( 2, chunkReader.ReadInt32() ) );
              }
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                tools.PenPressureGamma = Math.Max( 0.1f, Math.Min( 8.0f, chunkReader.ReadInt32() / 100.0f ) );
              }
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                tools.PenMinWidth = Math.Max( 0.0f, Math.Min( 128.0f, chunkReader.ReadInt32() / 10.0f ) );
              }
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                tools.PenMinAlpha = Math.Max( 0.0f, Math.Min( 1.0f, chunkReader.ReadInt32() / 100.0f ) );
              }
              if ( chunkReader.Size - chunkReader.Position >= 1 )
              {
                tools.PenFlipEraser = ( chunkReader.ReadUInt8() != 0 );
              }
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                tools.PenCursorIndex = Math.Max( 0, Math.Min( 15, chunkReader.ReadInt32() ) );
              }
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                int bindingCount = Math.Max( 0, Math.Min( 16, chunkReader.ReadInt32() ) );
                var bindings = new List<int>();
                for ( int i = 0; i < bindingCount; ++i )
                {
                  if ( chunkReader.Size - chunkReader.Position < 4 )
                  {
                    break;
                  }
                  bindings.Add( chunkReader.ReadInt32() );
                }
                tools.PenButtonBindings = bindings;
              }
              // Text spacing defaults, appended after the bindings list.
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                tools.TextCharSpacing = Math.Max( -32f, Math.Min( 256f, chunkReader.ReadInt32() / 10.0f ) );
              }
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                tools.TextLineSpacing = Math.Max( -64f, Math.Min( 256f, chunkReader.ReadInt32() / 10.0f ) );
              }
              if ( chunkReader.Size - chunkReader.Position >= 1 )
              {
                tools.GridVisible = ( chunkReader.ReadUInt8() != 0 );
              }
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                tools.GridSize = Math.Max( 4, Math.Min( 512, chunkReader.ReadInt32() ) );
              }
              if ( chunkReader.Size - chunkReader.Position >= 1 )
              {
                tools.SnapTextToGrid = ( chunkReader.ReadUInt8() != 0 );
              }
              OutlineToolSettings = tools;
            }
            break;
          case FileChunkConstants.MAP_CHARSET:
            {
              GR.Memory.ByteBuffer    data = new GR.Memory.ByteBuffer();
              chunkReader.ReadBlock( data, (uint)( chunkReader.Size - chunkReader.Position ) );

              Charsets[0].Charset.ReadFromBuffer( data );
            }
            break;
          case FileChunkConstants.MAP_CHARSET_META:
            {
              int index = chunkReader.ReadInt32();
              if ( ( index < 0 )
              ||   ( index > 255 ) )
              {
                // Corrupt — never grow the list from garbage.
                break;
              }
              var cs = EnsureCharsetSlot( index );
              charsetMetaSeen.Add( index );
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                cs.DisplayName = chunkReader.ReadString();
              }
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                cs.ExportName = chunkReader.ReadString();
              }
              if ( chunkReader.Size - chunkReader.Position >= 1 )
              {
                cs.ExportEnabled = ( chunkReader.ReadUInt8() != 0 );
              }
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                cs.RightClickAction = chunkReader.ReadString();
              }
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                cs.ShiftClickBlankTile = chunkReader.ReadString();
              }
              // Entity tiles (appended later): count, then (type ID, tile)
              // pairs. A META chunk without them predates per-charset entity
              // tiles; the post-pass migrates that charset.
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                int entityTileCount = chunkReader.ReadInt32();
                if ( ( entityTileCount >= 0 )
                &&   ( (long)entityTileCount * 8 <= (long)( chunkReader.Size - chunkReader.Position ) ) )
                {
                  cs.EntityTiles.Clear();
                  for ( int t = 0; t < entityTileCount; ++t )
                  {
                    int typeId = chunkReader.ReadInt32();
                    cs.EntityTiles[typeId] = chunkReader.ReadInt32();
                  }
                  entityTilesSeen.Add( index );
                }
              }
              // Standalone flag (appended later): a charset for the UI / menus
              // that no map may use.
              if ( chunkReader.Size - chunkReader.Position >= 1 )
              {
                cs.Standalone = ( chunkReader.ReadUInt8() != 0 );
              }
            }
            break;
          case FileChunkConstants.MAP_CHARSET_ENTRY:
            {
              // Read every sub-chunk first so the slot index (ENTRY_INFO) may
              // sit anywhere in the container — order independence.
              var entryChunks = new List<GR.IO.FileChunk>();
              while ( true )
              {
                var sub = new GR.IO.FileChunk();
                if ( !sub.ReadFromStream( chunkReader ) )
                {
                  break;
                }
                entryChunks.Add( sub );
              }
              int entryIndex = -1;
              foreach ( var sub in entryChunks )
              {
                if ( sub.Type == FileChunkConstants.MAP_CHARSET_ENTRY_INFO )
                {
                  entryIndex = sub.MemoryReader().ReadInt32();
                  break;
                }
              }
              if ( ( entryIndex < 1 )
              ||   ( entryIndex > 255 ) )
              {
                // Index 0 lives in the legacy chunks; anything else is corrupt.
                break;
              }
              var target = EnsureCharsetSlot( entryIndex );
              foreach ( var sub in entryChunks )
              {
                GR.IO.MemoryReader entryReader = sub.MemoryReader();
                switch ( sub.Type )
                {
                  case FileChunkConstants.MAP_CHARSET_ENTRY_DATA:
                    {
                      GR.Memory.ByteBuffer data = new GR.Memory.ByteBuffer();
                      entryReader.ReadBlock( data, (uint)( entryReader.Size - entryReader.Position ) );
                      target.Charset.ReadFromBuffer( data );
                    }
                    break;
                  case FileChunkConstants.MAP_TILE:
                    {
                      Tile tile = ReadTileChunk( entryReader );
                      target.Tiles.Add( tile );
                      tile.Index = target.Tiles.Count - 1;
                    }
                    break;
                }
              }
            }
            break;
          case FileChunkConstants.MAP_PROJECT_DATA:
            {
              GR.IO.FileChunk chunkData = new GR.IO.FileChunk();

              while ( chunkData.ReadFromStream( chunkReader ) )
              {
                GR.IO.MemoryReader subChunkReader = chunkData.MemoryReader();
                switch ( chunkData.Type )
                {
                  case FileChunkConstants.MULTICOLOR_DATA:
                    Mode = (TextMode)subChunkReader.ReadUInt8();
                    BackgroundColor = subChunkReader.ReadUInt8();
                    MultiColor1 = subChunkReader.ReadUInt8();
                    MultiColor2 = subChunkReader.ReadUInt8();
                    BGColor4 = subChunkReader.ReadUInt8();
                    break;
                  case FileChunkConstants.MAP_MARKER_TYPES:
                    {
                      MarkerType  mType = new MarkerType();
                      mType.ID = subChunkReader.ReadInt32();
                      mType.Name = subChunkReader.ReadString();
                      mType.Color = subChunkReader.ReadInt32();
                      if ( subChunkReader.Position < subChunkReader.Size )
                      {
                        mType.ExportSymbol = subChunkReader.ReadString();
                      }
                      if ( subChunkReader.Position < subChunkReader.Size )
                      {
                        mType.TagID = subChunkReader.ReadUInt8();
                      }
                      if ( subChunkReader.Position < subChunkReader.Size )
                      {
                        mType.Description = subChunkReader.ReadString();
                      }
                      MarkerTypes.Add( mType );
                    }
                    break;
                  case FileChunkConstants.MAP_ENTITY_TYPES:
                    {
                      EntityType  eType = new EntityType();
                      eType.ID = subChunkReader.ReadInt32();
                      eType.Name = subChunkReader.ReadString();
                      if ( subChunkReader.Position < subChunkReader.Size )
                      {
                        eType.ExportSymbol = subChunkReader.ReadString();
                      }
                      if ( subChunkReader.Position < subChunkReader.Size )
                      {
                        // The single pre-per-charset tile number: only used to
                        // migrate charsets whose META carries no entity tiles.
                        legacyEntityTiles[eType] = subChunkReader.ReadInt32();
                      }
                      if ( subChunkReader.Position < subChunkReader.Size )
                      {
                        eType.TagID = subChunkReader.ReadUInt8();
                      }
                      if ( subChunkReader.Position < subChunkReader.Size )
                      {
                        eType.PreviewCharsetIndex = subChunkReader.ReadUInt8();
                      }
                      if ( subChunkReader.Size - subChunkReader.Position >= 4 )
                      {
                        // Appended archetype property values: a count, then
                        // (property ID, value) pairs. Values of properties the
                        // project does not define are dropped once every chunk
                        // is read (PruneEntityPropertyValues - the definitions
                        // may follow in the file).
                        int valueCount = subChunkReader.ReadInt32();
                        for ( int vi = 0; vi < valueCount; ++vi )
                        {
                          if ( subChunkReader.Size - subChunkReader.Position < 8 )
                          {
                            break;
                          }
                          int propertyId = subChunkReader.ReadInt32();
                          eType.PropertyValues[propertyId] = subChunkReader.ReadInt32();
                        }
                      }
                      EntityTypes.Add( eType );
                    }
                    break;
                  case FileChunkConstants.MAP_ENTITY_PROPERTY:
                    {
                      // Layout: see FileChunkConstants.MAP_ENTITY_PROPERTY.
                      var property = new EntityProperty();
                      property.ID           = subChunkReader.ReadInt32();
                      property.Kind         = (EntityPropertyKind)subChunkReader.ReadUInt8();
                      property.Name         = Util.ReadStringUTF8( subChunkReader );
                      property.ExportSymbol = Util.ReadStringUTF8( subChunkReader );
                      property.Description  = Util.ReadStringUTF8( subChunkReader );
                      // Fields appended after Description are read here with
                      // "if ( subChunkReader.Position < subChunkReader.Size )".
                      if ( !Enum.IsDefined( typeof( EntityPropertyKind ), property.Kind ) )
                      {
                        property.Kind = EntityPropertyKind.BYTE;
                      }
                      EntityProperties.Add( property );
                    }
                    break;
                  case FileChunkConstants.MAP_STRING:
                    {
                      MapString ms = new MapString();
                      ms.Label = subChunkReader.ReadString();
                      if ( subChunkReader.Position < subChunkReader.Size )
                      {
                        ms.ClearTextAreaAtEnd = ( subChunkReader.ReadUInt8() != 0 );
                      }
                      for ( int li = 0; li < 4; ++li )
                      {
                        if ( subChunkReader.Position < subChunkReader.Size )
                        {
                          ms.Lines[li].Text = subChunkReader.ReadString();
                        }
                        if ( subChunkReader.Position < subChunkReader.Size )
                        {
                          ms.Lines[li].Terminator = subChunkReader.ReadUInt8();
                        }
                        // Validate against the four legal values: None,
                        // END_OF_LINE, PRESS_FIRE, SHOW_NEXT_PAGE_MARKER.
                        // Anything else is a corrupt/legacy byte — fall back
                        // to None so the line emits no terminator.
                        if ( ( ms.Lines[li].Terminator != MAP_STRING_NO_TERMINATOR )
                        &&   ( ms.Lines[li].Terminator != MAP_STRING_END_OF_LINE )
                        &&   ( ms.Lines[li].Terminator != MAP_STRING_PRESS_FIRE )
                        &&   ( ms.Lines[li].Terminator != MAP_STRING_SHOW_NEXT_PAGE_MARKER ) )
                        {
                          ms.Lines[li].Terminator = MAP_STRING_NO_TERMINATOR;
                        }
                        if ( subChunkReader.Position < subChunkReader.Size )
                        {
                          ms.Lines[li].ControlCode = subChunkReader.ReadUInt8();
                        }
                        if ( subChunkReader.Position < subChunkReader.Size )
                        {
                          ms.Lines[li].Justification = subChunkReader.ReadUInt8();
                          if ( ms.Lines[li].Justification > MAP_STRING_JUSTIFY_RIGHT )
                          {
                            ms.Lines[li].Justification = MAP_STRING_JUSTIFY_LEFT;
                          }
                        }
                      }
                      // Per-string numeric ID (append-only; old files
                      // without this byte keep the default of 0).
                      if ( subChunkReader.Position < subChunkReader.Size )
                      {
                        ms.StringID = subChunkReader.ReadUInt8();
                      }
                      // Line 4 (the 5th line) was appended AFTER StringID for
                      // forward-compat — old project files end at StringID
                      // and these reads simply fall through, leaving Line[4]
                      // at its default empty state. Order mirrors the writer:
                      // Text / Terminator / ControlCode / Justification.
                      if ( subChunkReader.Position < subChunkReader.Size )
                      {
                        ms.Lines[4].Text = subChunkReader.ReadString();
                      }
                      if ( subChunkReader.Position < subChunkReader.Size )
                      {
                        ms.Lines[4].Terminator = subChunkReader.ReadUInt8();
                      }
                      if ( ( ms.Lines[4].Terminator != MAP_STRING_NO_TERMINATOR )
                      &&   ( ms.Lines[4].Terminator != MAP_STRING_END_OF_LINE )
                      &&   ( ms.Lines[4].Terminator != MAP_STRING_PRESS_FIRE )
                      &&   ( ms.Lines[4].Terminator != MAP_STRING_SHOW_NEXT_PAGE_MARKER ) )
                      {
                        ms.Lines[4].Terminator = MAP_STRING_NO_TERMINATOR;
                      }
                      if ( subChunkReader.Position < subChunkReader.Size )
                      {
                        ms.Lines[4].ControlCode = subChunkReader.ReadUInt8();
                      }
                      if ( subChunkReader.Position < subChunkReader.Size )
                      {
                        ms.Lines[4].Justification = subChunkReader.ReadUInt8();
                        if ( ms.Lines[4].Justification > MAP_STRING_JUSTIFY_RIGHT )
                        {
                          ms.Lines[4].Justification = MAP_STRING_JUSTIFY_LEFT;
                        }
                      }
                      // (A short-lived per-string "show next page marker" byte
                      // was appended here by interim builds; it is no longer
                      // read — $FA is now a per-line Terminator value instead.
                      // Chunk reads are size-bounded, so the leftover byte in
                      // files saved by those builds is simply ignored.)
                      MapStrings.Add( ms );
                    }
                    break;
                  case FileChunkConstants.MAP_CUSTOM_EXPORT:
                    {
                      // Layout: see FileChunkConstants.MAP_CUSTOM_EXPORT. A string
                      // cut off by a shorter (older) chunk reads as "" - the
                      // UTF-8 reader is size-bounded like ReadString.
                      var export = new CustomExport();
                      export.ID          = subChunkReader.ReadInt32();
                      export.Active      = ( subChunkReader.ReadUInt8() != 0 );
                      export.Name        = Util.ReadStringUTF8( subChunkReader );
                      export.Directory   = Util.ReadStringUTF8( subChunkReader );
                      export.FileName    = Util.ReadStringUTF8( subChunkReader );
                      export.Description = NormalizeLineEndings( Util.ReadStringUTF8( subChunkReader ) );
                      export.Content     = NormalizeLineEndings( Util.ReadStringUTF8( subChunkReader ) );
                      // Fields appended after Content are read here with
                      // "if ( subChunkReader.Position < subChunkReader.Size )".
                      CustomExports.Add( export );
                    }
                    break;
                  case FileChunkConstants.MAP_TILE:
                    {
                      // Charset 0's tiles (charsets >= 1 carry theirs inside
                      // their MAP_CHARSET_ENTRY).
                      Tile tile = ReadTileChunk( subChunkReader );
                      Charsets[0].Tiles.Add( tile );
                      tile.Index = Charsets[0].Tiles.Count - 1;
                    }
                    break;
                  case FileChunkConstants.MAP:
                    {
                      Map map = new Map();
                      ReadMapFromBody( subChunkReader, map );
                      Maps.Add( map );
                    }
                    break;
                }
              }
            }
            break;
          case FileChunkConstants.MAP_PROJECT_EXPORT_SETTINGS:
            {
              uint version = chunkReader.ReadUInt32();
              if ( version >= 13 )
              {
                Settings.ExportDataIndex = chunkReader.ReadInt32();
                Settings.ExportOrientationIndex = chunkReader.ReadInt32();
                Settings.ExportMethodIndex = chunkReader.ReadInt32();
                Settings.Assembly.PrefixWith = ( chunkReader.ReadInt32() != 0 );
                Settings.Assembly.Prefix = chunkReader.ReadString();
                Settings.Assembly.WrapAt = ( chunkReader.ReadInt32() != 0 );
                Settings.Assembly.WrapByteCount = chunkReader.ReadInt32();
                Settings.Assembly.ExportHex = ( chunkReader.ReadInt32() != 0 );
                Settings.Assembly.VariableNameLabelPrefixEnabled = ( chunkReader.ReadInt32() != 0 );
                Settings.Assembly.VariableNameLabelPrefix = chunkReader.ReadString();
                Settings.Assembly.IncludeSemicolonAfterSimpleLabels = ( chunkReader.ReadInt32() != 0 );
                Settings.Assembly.MapSizeCommentEnabled = ( chunkReader.ReadInt32() != 0 );
                Settings.Assembly.CommentChars = chunkReader.ReadString();
                Settings.Assembly.EmptyTileCompressionEnabled = ( chunkReader.ReadInt32() != 0 );
                Settings.Assembly.EmptyTileIndex = chunkReader.ReadInt32();
                Settings.Assembly.SaveOnExport = ( chunkReader.ReadInt32() != 0 );
                Settings.Assembly.ExportDirectory = chunkReader.ReadString();
                Settings.Assembly.ExportFilename = chunkReader.ReadString();
                Settings.Binary.PrefixLoadAddress = ( chunkReader.ReadInt32() != 0 );
                Settings.Binary.PrefixLoadAddressHex = chunkReader.ReadString();
                Settings.CharsetBinary.PrefixLoadAddress = ( chunkReader.ReadInt32() != 0 );
                Settings.CharsetBinary.PrefixLoadAddressHex = chunkReader.ReadString();
                Settings.CharsetProject.TargetFilename = chunkReader.ReadString();
                Settings.Charscreen.TargetFilename = chunkReader.ReadString();
                Settings.Assembly.ExportTilesetColors = ( chunkReader.ReadInt32() != 0 );
                Settings.Assembly.ExportMapColors = ( chunkReader.ReadInt32() != 0 );
                Settings.Assembly.AddFilenamespace = ( chunkReader.ReadInt32() != 0 );
                Settings.Assembly.Filenamespace = chunkReader.ReadString();
                Settings.Assembly.WrapMapData = ( chunkReader.ReadInt32() != 0 );
                Settings.Assembly.ExportCharset = ( chunkReader.ReadInt32() != 0 );
                Settings.Assembly.CharsetExportDirectory = chunkReader.ReadString();
                Settings.Assembly.CharsetExportFilename = chunkReader.ReadString();
                Settings.Assembly.AlwaysOverwrite = ( chunkReader.ReadInt32() != 0 );
                Settings.Assembly.ExportMapAsCharAndColors = ( chunkReader.ReadInt32() != 0 );
                Settings.Assembly.ExportPassableBitfields = ( chunkReader.ReadInt32() != 0 );
                Settings.Assembly.ExportPassableBitfieldsAsBinary = ( chunkReader.ReadInt32() != 0 );
                if ( chunkReader.Position < chunkReader.Size )
                {
                  DesignerBackgroundColor = chunkReader.ReadInt32();
                }
                if ( version >= 14 )
                {
                  Settings.Assembly.ExportMarkers = ( chunkReader.ReadInt32() != 0 );
                }
                if ( version >= 15 )
                {
                  Settings.Assembly.PrefixCode = chunkReader.ReadString();
                }
                if ( version >= 16 )
                {
                  Settings.GameBinary.ExportMarkers = ( chunkReader.ReadInt32() != 0 );
                  Settings.GameBinary.ExportColors = ( chunkReader.ReadInt32() != 0 );
                  Settings.GameBinary.ExportPassableBits = ( chunkReader.ReadInt32() != 0 );
                  Settings.GameBinary.PrefixLoadAddress = ( chunkReader.ReadInt32() != 0 );
                  Settings.GameBinary.PrefixLoadAddressHex = chunkReader.ReadString();
                  Settings.GameBinary.SaveOnExport = ( chunkReader.ReadInt32() != 0 );
                  Settings.GameBinary.ExportDirectory = chunkReader.ReadString();
                  Settings.GameBinary.ExportFilename = chunkReader.ReadString();
                }
                if ( version >= 17 )
                {
                  // (retired) absolute base address — consume the two slots so the
                  // sequential read stays aligned for every field after them. The
                  // values are ignored; export is always file-relative now.
                  chunkReader.ReadInt32();
                  chunkReader.ReadString();
                }
                if ( version >= 18 )
                {
                  Settings.GameBinary.ExportCharset = ( chunkReader.ReadInt32() != 0 );
                  Settings.GameBinary.CharsetExportDirectory = chunkReader.ReadString();
                  Settings.GameBinary.CharsetExportFilename = chunkReader.ReadString();
                  Settings.GameBinary.CharsetPrefixLoadAddress = ( chunkReader.ReadInt32() != 0 );
                  Settings.GameBinary.CharsetPrefixLoadAddressHex = chunkReader.ReadString();
                  Settings.GameBinary.GenerateDefFile = ( chunkReader.ReadInt32() != 0 );
                }
                if ( version >= 19 )
                {
                  Settings.GameBinary.ExportHeaderAsm = ( chunkReader.ReadInt32() != 0 );
                }
                if ( version >= 20 )
                {
                  Settings.GameBinary.HeaderAsmDirectory = chunkReader.ReadString();
                }
                if ( version >= 21 )
                {
                  Settings.GameBinary.HeaderAsmFilename = chunkReader.ReadString();
                  Settings.GameBinary.ExportMarkerLabels = ( chunkReader.ReadInt32() != 0 );
                  Settings.GameBinary.MarkerLabelsDirectory = chunkReader.ReadString();
                  Settings.GameBinary.MarkerLabelsFilename = chunkReader.ReadString();
                  // Defaults if a newer field is somehow empty
                  if ( string.IsNullOrEmpty( Settings.GameBinary.HeaderAsmFilename ) )
                  {
                    Settings.GameBinary.HeaderAsmFilename = "map_header.asm";
                  }
                  if ( string.IsNullOrEmpty( Settings.GameBinary.MarkerLabelsFilename ) )
                  {
                    Settings.GameBinary.MarkerLabelsFilename = "map_markers.asm";
                  }
                }
                if ( version >= 22 )
                {
                  Settings.GameBinary.HeaderAsmPrefix = chunkReader.ReadString();
                  Settings.GameBinary.MarkerLabelsPrefix = chunkReader.ReadString();
                }
                if ( version >= 23 )
                {
                  Settings.GameBinary.ExportEntityLabels = ( chunkReader.ReadInt32() != 0 );
                  Settings.GameBinary.EntityLabelsDirectory = chunkReader.ReadString();
                  Settings.GameBinary.EntityLabelsFilename = chunkReader.ReadString();
                  Settings.GameBinary.EntityLabelsPrefix = chunkReader.ReadString();
                  if ( string.IsNullOrEmpty( Settings.GameBinary.EntityLabelsFilename ) )
                  {
                    Settings.GameBinary.EntityLabelsFilename = "map_entities.asm";
                  }
                }
                if ( version >= 24 )
                {
                  Settings.GameBinary.ExportMapStrings = ( chunkReader.ReadInt32() != 0 );
                  Settings.GameBinary.MapStringsDirectory = chunkReader.ReadString();
                  Settings.GameBinary.MapStringsFilename = chunkReader.ReadString();
                  Settings.GameBinary.MapStringsPrefix = chunkReader.ReadString();
                  if ( string.IsNullOrEmpty( Settings.GameBinary.MapStringsFilename ) )
                  {
                    Settings.GameBinary.MapStringsFilename = "map_strings.asm";
                  }
                }
              }
              // Optional appended ARGB canvas color — older project files
              // stop here and the editor will fall back to the legacy
              // palette-index field. Sentinel 0 (alpha = 0) also means
              // "use legacy"; real picks always carry alpha 0xFF.
              if ( chunkReader.Size - chunkReader.Position >= 4 )
              {
                DesignerBackgroundColorARGB = chunkReader.ReadUInt32();
              }
              // version 25: max export size warning — written after the ARGB tail.
              if ( version >= 25 )
              {
                Settings.GameBinary.MaxExportSizeEnabled = ( chunkReader.ReadInt32() != 0 );
                Settings.GameBinary.MaxExportSizeText = chunkReader.ReadString();
              }
              // version 26: optional post-export compression (Compress map).
              if ( version >= 26 )
              {
                Settings.GameBinary.CompressMap = ( chunkReader.ReadInt32() != 0 );
                Settings.GameBinary.Compressor = chunkReader.ReadString();
                Settings.GameBinary.CompressFilename = chunkReader.ReadString();
              }
              // version 27: compressed-map output directory.
              if ( version >= 27 )
              {
                Settings.GameBinary.CompressDirectory = chunkReader.ReadString();
              }
              // version 28: override compressed-map load address.
              if ( version >= 28 )
              {
                Settings.GameBinary.OverrideLoadAddress = ( chunkReader.ReadInt32() != 0 );
                Settings.GameBinary.OverrideLoadAddressHex = chunkReader.ReadString();
              }
              // version 29: charset-labels and map-labels sidecars (blank
              // file names fall back to the defaults, like the other sidecars).
              if ( version >= 29 )
              {
                Settings.GameBinary.ExportCharsetLabels = ( chunkReader.ReadInt32() != 0 );
                Settings.GameBinary.CharsetLabelsFilename = chunkReader.ReadString();
                if ( string.IsNullOrEmpty( Settings.GameBinary.CharsetLabelsFilename ) )
                {
                  Settings.GameBinary.CharsetLabelsFilename = "map_charsets.asm";
                }
                Settings.GameBinary.CharsetLabelsPrefix = chunkReader.ReadString();
                Settings.GameBinary.ExportMapLabels = ( chunkReader.ReadInt32() != 0 );
                Settings.GameBinary.MapLabelsFilename = chunkReader.ReadString();
                if ( string.IsNullOrEmpty( Settings.GameBinary.MapLabelsFilename ) )
                {
                  Settings.GameBinary.MapLabelsFilename = "map_names.asm";
                }
                Settings.GameBinary.MapLabelsPrefix = chunkReader.ReadString();
                // per-map export: charset file name pattern (appended later)
                if ( chunkReader.Size - chunkReader.Position >= 4 )
                {
                  Settings.GameBinary.CharsetFilenamePattern = chunkReader.ReadString();
                }
                // charset compression (appended later; absent = off)
                if ( chunkReader.Size - chunkReader.Position >= 4 )
                {
                  Settings.GameBinary.CompressCharsets = ( chunkReader.ReadInt32() != 0 );
                }
                if ( chunkReader.Size - chunkReader.Position >= 4 )
                {
                  Settings.GameBinary.CharsetCompressor = chunkReader.ReadString();
                }
                if ( chunkReader.Size - chunkReader.Position >= 4 )
                {
                  Settings.GameBinary.CharsetOverrideLoadAddress = ( chunkReader.ReadInt32() != 0 );
                }
                if ( chunkReader.Size - chunkReader.Position >= 4 )
                {
                  Settings.GameBinary.CharsetOverrideLoadAddressHex = chunkReader.ReadString();
                }
                if ( chunkReader.Size - chunkReader.Position >= 4 )
                {
                  Settings.GameBinary.CharsetCompressFilename = chunkReader.ReadString();
                }
              }
            }
            break;
        }
      }
      memReader.Close();


      // OutlineGuid uniqueness sanitize: two live maps must never share a
      // GUID (the sidecar outline images are keyed by it). Duplicates can
      // exist in files saved before btnMapCopy_Click assigned fresh GUIDs,
      // or after hand-editing. First holder keeps the GUID (and thus the
      // outline image); later holders are reset to "" = assigned lazily on
      // first outline use. Empty GUIDs stay empty here on purpose — maps
      // that never use an outline never need one.
      var seenOutlineGuids = new HashSet<string>();
      foreach ( var map in Maps )
      {
        if ( string.IsNullOrEmpty( map.OutlineGuid ) )
        {
          continue;
        }
        if ( !seenOutlineGuids.Add( map.OutlineGuid ) )
        {
          map.OutlineGuid = "";
        }
      }

      // Map IDs: files saved before they existed get them here (the editor
      // only marks the project modified for real edits - the IDs ride the
      // next save).
      AssignMissingMapIDs();

      // ---- Multiple charsets post-pass (chunk order independent) ----
      if ( !charsetMetaSeen.Contains( 0 ) )
      {
        // Legacy file (or one written by a build without META): charset 0's
        // per-charset metadata comes from the project-level fields it
        // replaced. ExportEnabled is TRUE regardless of the old ExportCharset
        // flags — they only meant "also write the .chr file"; mapping them
        // here would drop charset 0 (and its tile tables) from every
        // single-charset project that never ticked the box. The export NAME
        // follows the flag that was set, so a project that never wrote a
        // charset file keeps not writing one.
        Charsets[0].RightClickAction    = legacyRightClickAction ?? "";
        Charsets[0].ShiftClickBlankTile = legacyShiftClickBlankTile ?? "";
        Charsets[0].ExportEnabled       = true;
        Charsets[0].Standalone          = false;
        if ( ( Settings.GameBinary.ExportCharset )
        &&   ( !string.IsNullOrEmpty( Settings.GameBinary.CharsetExportFilename ) ) )
        {
          Charsets[0].ExportName = Settings.GameBinary.CharsetExportFilename;
        }
        else if ( ( Settings.Assembly.ExportCharset )
        &&        ( !string.IsNullOrEmpty( Settings.Assembly.CharsetExportFilename ) ) )
        {
          Charsets[0].ExportName = Settings.Assembly.CharsetExportFilename;
        }
        else
        {
          Charsets[0].ExportName = "";
        }
      }
      // Per-charset entity tiles: a charset whose META carried none (a file
      // from before them) gets every type's old single tile number, so every
      // map still draws and exports what it did. Then drop entries of types
      // that no longer exist - an older build may have deleted a type, and
      // its ID can come back with the next new type.
      for ( int ci = 0; ci < Charsets.Count; ++ci )
      {
        if ( entityTilesSeen.Contains( ci ) )
        {
          continue;
        }
        foreach ( var pair in legacyEntityTiles )
        {
          Charsets[ci].SetEntityTile( pair.Key, pair.Value );
        }
      }
      // Values of archetype properties the project does not define go: a
      // deleted property's ID may be reused by a later one.
      PruneEntityPropertyValues();
      var liveEntityTypeIds = new HashSet<int>();
      foreach ( var type in EntityTypes )
      {
        liveEntityTypeIds.Add( type.ID );
      }
      foreach ( var cs in Charsets )
      {
        var staleIds = new List<int>();
        foreach ( int typeId in cs.EntityTiles.Keys )
        {
          if ( !liveEntityTypeIds.Contains( typeId ) )
          {
            staleIds.Add( typeId );
          }
        }
        foreach ( int typeId in staleIds )
        {
          cs.EntityTiles.Remove( typeId );
        }
      }
      ClampCharsetReferences();
      // Modes are per charset since project-info version 7. Older files were
      // kept in lockstep by the editor (the project mode stamped into every
      // charset on load), so they are stamped ONCE here and look exactly as
      // they did; from then on each charset keeps its own mode.
      if ( projectInfoVersion < 7 )
      {
        SetAllCharsetsMode( Lookup.TextCharModeFromTextMode( Mode ) );
      }
      // No map may use a standalone charset. A file that binds one anyway
      // (hand-edited, or re-saved by a build without the flag) keeps the
      // binding and loses the flag - nothing is silently rebound.
      foreach ( var map in Maps )
      {
        CharsetOf( map ).Standalone = false;
      }
      SyncCharsetColorsFromProject();
      return true;
    }



    public GR.Memory.ByteBuffer ExportAsTiles( int CharsetIndex = 0 )
    {
      // Tile library of ONE charset (default: charset 0). Map-based exports
      // resolve tiles per map through CharsetOf( map ) instead.
      var tiles = CharsetAt( CharsetIndex ).Tiles;
      GR.Memory.ByteBuffer    tileData = new GR.Memory.ByteBuffer();

      // find max tile size
      int     tileW = 1;
      int     tileH = 1;

      foreach ( var tile in tiles )
      {
        if ( tile.Chars.Width > tileW )
        {
          tileW = tile.Chars.Width;
        }
        if ( tile.Chars.Height > tileH )
        {
          tileH = tile.Chars.Height;
        }
      }

      for ( int j = 0; j < tileH; ++j )
      {
        for ( int i = 0; i < tileW; ++i )
        {
          foreach ( Formats.MapProject.Tile tile in tiles )
          {
            if ( ( i < tile.Chars.Width )
            &&   ( j < tile.Chars.Height ) )
            {
              tileData.AppendU8( (byte)tile.Chars[i,j].Character );
            }
            else
            {
              tileData.AppendU8( 0 );
            }
            if ( ( i < tile.Chars.Width )
            &&   ( j < tile.Chars.Height ) )
            {
              tileData.AppendU8( (byte)tile.Chars[i, j].Color );
            }
            else
            {
              tileData.AppendU8( 0 );
            }
          }
        }
      }
      return tileData;
    }



    public GR.Memory.ByteBuffer ExportMapsAsBuffer( bool RowByRow )
    {
      // Maps flagged "not exported" are skipped — same rule as the game binary.
      var exportMaps = ExportedMaps();
      GR.Memory.ByteBuffer    mapData = new GR.Memory.ByteBuffer();


      foreach ( var map in exportMaps )
      {
        mapData.Append( ExportMapAsBuffer( map, RowByRow ) );
      }
      return mapData;
    }



    public string ExportMapsAsAssembly( string Prefix, bool RowByRow )
    {
      StringBuilder   sb = new StringBuilder();

      foreach ( var map in Maps )
      {
        GR.Memory.ByteBuffer      mapData = ExportMapAsBuffer( map, RowByRow );

        sb.Append( Prefix );
        sb.AppendLine( map.Name );

      }
      return sb.ToString();
    }



    public GR.Memory.ByteBuffer ExportMapAsBuffer( Map Map, bool RowByRow )
    {
      GR.Memory.ByteBuffer mapDataBuffer = new GR.Memory.ByteBuffer( (uint)( Map.Tiles.Width * Map.Tiles.Height ) );

      if ( RowByRow )
      {
        for ( int y = 0; y < Map.Tiles.Height; ++y )
        {
          for ( int x = 0; x < Map.Tiles.Width; ++x )
          {
            mapDataBuffer.SetU8At( x + y * Map.Tiles.Width, (byte)GetExportTileIndex( Map, Map.Tiles[x, y] ) );
          }
        }
      }
      else
      {
        for ( int x = 0; x < Map.Tiles.Width; ++x )
        {
          for ( int y = 0; y < Map.Tiles.Height; ++y )          
          {
            mapDataBuffer.SetU8At( x + y * Map.Tiles.Width, (byte)GetExportTileIndex( Map, Map.Tiles[x, y] ) );
          }
        }
      }
      return mapDataBuffer;
    }



    public bool ExportTilesAsElements( out string TileData, string LabelPrefix, bool WrapData, int WrapByteCount, string DataByteDirective, int CharsetIndex = 0 )
    {
      // Tile library of ONE charset (default: charset 0). Map-based exports
      // resolve tiles per map through CharsetOf( map ) instead.
      var tiles = CharsetAt( CharsetIndex ).Tiles;
      GR.Memory.ByteBuffer tileDataW = new GR.Memory.ByteBuffer();
      GR.Memory.ByteBuffer tileDataH = new GR.Memory.ByteBuffer();

      StringBuilder sbTileCharLo = new StringBuilder();
      StringBuilder sbTileCharHi = new StringBuilder();
      StringBuilder sbTileColorLo = new StringBuilder();
      StringBuilder sbTileColorHi = new StringBuilder();
      StringBuilder sbTileChars = new StringBuilder();
      StringBuilder sbTileColors = new StringBuilder();

      GR.Memory.ByteBuffer tileDataChars = new GR.Memory.ByteBuffer();
      GR.Memory.ByteBuffer tileDataHi = new GR.Memory.ByteBuffer();

      var usedLabels = new Dictionary<string, int>();

      foreach ( Formats.MapProject.Tile tile in tiles )
      {
        tileDataW.AppendU8( (byte)tile.Chars.Width );
        tileDataH.AppendU8( (byte)tile.Chars.Height );

        string    normalizedLabel = NormalizeAsLabel( tile.Name ).ToUpper();
        if ( usedLabels.ContainsKey( normalizedLabel ) )
        {
          int   subIndex = usedLabels[normalizedLabel] + 1;

          usedLabels[normalizedLabel] = subIndex;
          normalizedLabel += "_" + subIndex;
        }
        else
        {
          usedLabels.Add( normalizedLabel, 1 );
        }

        sbTileCharLo.Append( DataByteDirective );
        sbTileCharLo.AppendLine( " <" + LabelPrefix + "TILE_CHAR_" + normalizedLabel );
        sbTileCharHi.Append( DataByteDirective );
        sbTileCharHi.AppendLine( " >" + LabelPrefix + "TILE_CHAR_" + normalizedLabel );

        sbTileColorLo.Append( DataByteDirective );
        sbTileColorLo.AppendLine( " <" + LabelPrefix + "TILE_COLOR_" + normalizedLabel );
        sbTileColorHi.Append( DataByteDirective );
        sbTileColorHi.AppendLine( " >" + LabelPrefix + "TILE_COLOR_" + normalizedLabel );

        sbTileChars.AppendLine( LabelPrefix + "TILE_CHAR_" + normalizedLabel );

        var tileCharData = new GR.Memory.ByteBuffer();
        for ( int j = 0; j < tile.Chars.Height; ++j )
        {
          for ( int i = 0; i < tile.Chars.Width; ++i )
          {
            tileCharData.AppendU8( tile.Chars[i, j].Character );
          }
        }
        sbTileChars.AppendLine( Util.ToASMData( tileCharData, WrapData, WrapByteCount, DataByteDirective ) );


        sbTileColors.AppendLine( LabelPrefix + "TILE_COLOR_" + normalizedLabel );

        var tileColorData = new GR.Memory.ByteBuffer();
        for ( int j = 0; j < tile.Chars.Height; ++j )
        {
          for ( int i = 0; i < tile.Chars.Width; ++i )
          {
            tileColorData.AppendU8( tile.Chars[i, j].Color );
          }
        }
        sbTileColors.AppendLine( Util.ToASMData( tileColorData, WrapData, WrapByteCount, DataByteDirective ) );

      }
      TileData = LabelPrefix + "NUM_TILES = " + tiles.Count + System.Environment.NewLine
                + LabelPrefix + "TILE_WIDTH" + System.Environment.NewLine + Util.ToASMData( tileDataW, WrapData, WrapByteCount, DataByteDirective ) + System.Environment.NewLine
                + LabelPrefix + "TILE_HEIGHT" + System.Environment.NewLine + Util.ToASMData( tileDataH, WrapData, WrapByteCount, DataByteDirective ) + System.Environment.NewLine
                + LabelPrefix + "TILE_CHARS_LO" + System.Environment.NewLine
                + sbTileCharLo.ToString() + System.Environment.NewLine
                + LabelPrefix + "TILE_CHARS_HI" + System.Environment.NewLine
                + sbTileCharHi.ToString() + System.Environment.NewLine
                + LabelPrefix + "TILE_COLORS_LO" + System.Environment.NewLine
                + sbTileColorLo.ToString() + System.Environment.NewLine
                + LabelPrefix + "TILE_COLORS_HI" + System.Environment.NewLine
                + sbTileColorHi.ToString() + System.Environment.NewLine
                + sbTileChars.ToString() + System.Environment.NewLine
                + sbTileColors.ToString() + System.Environment.NewLine;
      return true;
    }



    public bool ExportTilesAsAssembly( out string TileData, string LabelPrefix, bool WrapData, int WrapByteCount, string DataByteDirective, int CharsetIndex = 0 )
    {
      // Tile library of ONE charset (default: charset 0). Map-based exports
      // resolve tiles per map through CharsetOf( map ) instead.
      var tiles = CharsetAt( CharsetIndex ).Tiles;
      int   maxTileWidth = 0;
      int   maxTileHeight = 0;
      foreach ( var tile in tiles )
      {
        if ( tile.Chars.Width > maxTileWidth )
        {
          maxTileWidth = tile.Chars.Width;
        }
        if ( tile.Chars.Height > maxTileHeight )
        {
          maxTileHeight = tile.Chars.Height;
        }
      }

      GR.Memory.ByteBuffer[]  tileCharData = new GR.Memory.ByteBuffer[maxTileWidth * maxTileHeight];
      GR.Memory.ByteBuffer[]  tileColorData = new GR.Memory.ByteBuffer[maxTileWidth * maxTileHeight];
      for ( int j = 0; j < maxTileHeight; ++j )
      {
        for ( int i = 0; i < maxTileWidth; ++i )
        {
          tileCharData[i + j * maxTileWidth] = new GR.Memory.ByteBuffer( (uint)tiles.Count );
          tileColorData[i + j * maxTileWidth] = new GR.Memory.ByteBuffer( (uint)tiles.Count );
        }
      }


      int tileIndex = 0;
      
      for ( int j = 0; j < maxTileHeight; ++j )
      {
        for ( int i = 0; i < maxTileWidth; ++i )
        {
          tileIndex = 0;
          foreach ( var tile in tiles )
          {
            if ( ( i < tile.Chars.Width )
            &&   ( j < tile.Chars.Height ) )
            {
              tileCharData[i + j * maxTileWidth].SetU8At( tileIndex, tile.Chars[i, j].Character );
              tileColorData[i + j * maxTileWidth].SetU8At( tileIndex, tile.Chars[i, j].Color );
            }
            ++tileIndex;
          }
        }
      }

      StringBuilder sb = new StringBuilder();

      sb.AppendLine( LabelPrefix + "NUM_TILES = " + tiles.Count );
      sb.AppendLine();
      if ( ( Settings.Assembly.MapSizeCommentEnabled ) && ( !string.IsNullOrEmpty( Settings.Assembly.CommentChars ) ) )
      {
        for ( int i = 0; i < tiles.Count; ++i )
        {
          sb.AppendLine( Settings.Assembly.CommentChars + " " + i.ToString( "D2" ) + ": " + tiles[i].Name );
        }
      }

      for ( int j = 0; j < maxTileHeight; ++j )
      {
        for ( int i = 0; i < maxTileWidth; ++i )
        {
          sb.Append( LabelPrefix + "TILE_CHARS_" );
          sb.Append( i );
          sb.Append( "_" );
          sb.Append( j );
          sb.AppendLine();

          sb.AppendLine( Util.ToASMData( tileCharData[i + j * maxTileWidth], WrapData, WrapByteCount, DataByteDirective ) );
          sb.AppendLine();
        }
      }
      for ( int j = 0; j < maxTileHeight; ++j )
      {
        for ( int i = 0; i < maxTileWidth; ++i )
        {
          sb.Append( LabelPrefix + "TILE_COLORS_" );
          sb.Append( i );
          sb.Append( "_" );
          sb.Append( j );
          sb.AppendLine();

          sb.AppendLine( Util.ToASMData( tileColorData[i + j * maxTileWidth], WrapData, WrapByteCount, DataByteDirective ) );
          sb.AppendLine();
        }
      }
      TileData = sb.ToString();
      return true;
    }



    public bool ExportTileNamesAsAssembly( out string TileData, string LabelPrefix, int CharsetIndex = 0 )
    {
      // Tile library of ONE charset (default: charset 0). Map-based exports
      // resolve tiles per map through CharsetOf( map ) instead.
      var tiles = CharsetAt( CharsetIndex ).Tiles;
      TileData = "";

      var sb = new StringBuilder();

      var usedLabels = new Dictionary<string, int>();

      string  prefix = NormalizeAsLabel( LabelPrefix );
      for ( int i = 0; i < tiles.Count; ++i )
      {
        sb.Append( prefix );
        sb.Append( "TILE_NAME_" );

        string    normalizedLabel = NormalizeAsLabel( tiles[i].Name ).ToUpper();
        if ( usedLabels.ContainsKey( normalizedLabel ) )
        {
          int   subIndex = usedLabels[normalizedLabel] + 1;

          usedLabels[normalizedLabel] = subIndex;
          normalizedLabel += "_" + subIndex;
        }
        else
        {
          usedLabels.Add( normalizedLabel, 1 );
        }

        sb.Append( normalizedLabel );
        sb.Append( "=" );
        sb.Append( i );
        sb.AppendLine();
      }
      TileData = sb.ToString();
      return true;
    }



    public bool ExportTileDataAsAssembly( out string TileData, string LabelPrefix, bool WrapData, int WrapByteCount, string DataByteDirective, int CharsetIndex = 0 )
    {
      // Tile library of ONE charset (default: charset 0). Map-based exports
      // resolve tiles per map through CharsetOf( map ) instead.
      var tiles = CharsetAt( CharsetIndex ).Tiles;
      var sbTileChars = new StringBuilder();
      var sbTileColors = new StringBuilder();

      int tileIndex = 0;
      foreach ( var tile in tiles )
      {
        sbTileChars.Append( LabelPrefix );
        sbTileChars.Append( '_' );
        sbTileChars.Append( tileIndex );
        sbTileChars.AppendLine( "_CHARS" );
        sbTileChars.Append( DataByteDirective );
        sbTileChars.Append( ' ' );

        sbTileColors.Append( LabelPrefix );
        sbTileColors.Append( '_' );
        sbTileColors.Append( tileIndex );
        sbTileColors.AppendLine( "_COLORS" );
        sbTileColors.Append( DataByteDirective );
        sbTileColors.Append( ' ' );
        for ( int j = 0; j < tile.Chars.Height; ++j )
        {
          for ( int i = 0; i < tile.Chars.Width; ++i )
          {
            sbTileChars.Append( "$" );
            sbTileChars.Append( tile.Chars[i, j].Character.ToString( "X2" ) );
            sbTileColors.Append( "$" );
            sbTileColors.Append( tile.Chars[i, j].Color.ToString( "X2" ) );

            if ( ( i + 1 < tile.Chars.Width )
            ||   ( j + 1 < tile.Chars.Height ) )
            {
              sbTileChars.Append( ',' );
              sbTileColors.Append( ',' );
            }
          }
        }
        sbTileChars.AppendLine();
        sbTileColors.AppendLine();
        ++tileIndex;
      }

      var sb = new StringBuilder();

      TileData = sb.ToString() + sbTileChars.ToString() + sbTileColors.ToString();
      return true;
    }



    public bool ExportMapsAsAssembly( bool Vertical, out string MapData, string LabelPrefix, bool WrapData, int WrapByteCount, string DataByteDirective, string CommentChars )
    {
      // Maps flagged "not exported" are skipped — same rule as the game binary.
      var exportMaps = ExportedMaps();
      bool hasExtraData = false;
      foreach ( var map in exportMaps )
      {
        if ( map.ExtraDataText.Length > 0 )
        {
          hasExtraData = true;
          break;
        }
      }

      StringBuilder sbMaps = new StringBuilder();

      sbMaps.Append( LabelPrefix );
      sbMaps.Append( "NUM_MAPS = " );
      sbMaps.AppendLine( exportMaps.Count.ToString() );

      sbMaps.Append( LabelPrefix );
      sbMaps.AppendLine( "MAP_LIST_LO" );
      for ( int i = 0; i < exportMaps.Count; ++i )
      {
        sbMaps.Append( DataByteDirective );
        sbMaps.Append( ' ' );
        sbMaps.AppendLine( "<" + LabelPrefix + "MAP_" + NormalizeAsLabel( exportMaps[i].Name.ToUpper() ) );
      }
      sbMaps.AppendLine();
      sbMaps.Append( LabelPrefix );
      sbMaps.AppendLine( "MAP_LIST_HI" );
      for ( int i = 0; i < exportMaps.Count; ++i )
      {
        sbMaps.Append( DataByteDirective );
        sbMaps.Append( ' ' );
        sbMaps.AppendLine( ">" + LabelPrefix + "MAP_" + NormalizeAsLabel( exportMaps[i].Name.ToUpper() ) );
      }
      sbMaps.AppendLine();

      if ( ( Settings.Assembly.ExportMapAsCharAndColors )
      &&   ( Settings.Assembly.ExportMapColors ) )
      {
        sbMaps.Append( LabelPrefix );
        sbMaps.AppendLine( "MAPS_COLOR_TABLE_LOW" );
        for ( int i = 0; i < exportMaps.Count; ++i )
        {
          sbMaps.Append( DataByteDirective );
          sbMaps.Append( ' ' );
          sbMaps.AppendLine( "<" + LabelPrefix + "MAP_" + NormalizeAsLabel( exportMaps[i].Name.ToUpper() ) + "_COLOR" );
        }
        sbMaps.AppendLine();
        sbMaps.Append( LabelPrefix );
        sbMaps.AppendLine( "MAPS_COLOR_TABLE_HIGH" );
        for ( int i = 0; i < exportMaps.Count; ++i )
        {
          sbMaps.Append( DataByteDirective );
          sbMaps.Append( ' ' );
        }
        sbMaps.AppendLine();
      }

      if ( Settings.Assembly.ExportPassableBitfields )
      {
        sbMaps.Append( LabelPrefix );
        sbMaps.AppendLine( "MAPS_PASSABLE_BITS_TABLE_LOW" );
        for ( int i = 0; i < exportMaps.Count; ++i )
        {
          sbMaps.Append( DataByteDirective );
          sbMaps.Append( ' ' );
          sbMaps.AppendLine( "<" + LabelPrefix + "MAP_" + NormalizeAsLabel( exportMaps[i].Name.ToUpper() ) + "_PASSABLE_BITS" );
        }
        sbMaps.AppendLine();
        sbMaps.Append( LabelPrefix );
        sbMaps.AppendLine( "MAPS_PASSABLE_BITS_TABLE_HIGH" );
        for ( int i = 0; i < exportMaps.Count; ++i )
        {
          sbMaps.Append( DataByteDirective );
          sbMaps.Append( ' ' );
          sbMaps.AppendLine( ">" + LabelPrefix + "MAP_" + NormalizeAsLabel( exportMaps[i].Name.ToUpper() ) + "_PASSABLE_BITS" );
        }
        sbMaps.AppendLine();
      }

      if ( hasExtraData )
      {
        sbMaps.Append( LabelPrefix );
        sbMaps.AppendLine( "MAP_EXTRA_DATA_LIST_LO" );
        for ( int i = 0; i < exportMaps.Count; ++i )
        {
          sbMaps.Append( DataByteDirective );
          sbMaps.Append( ' ' );
          sbMaps.AppendLine( "<" + LabelPrefix + "MAP_EXTRA_DATA_" + NormalizeAsLabel( exportMaps[i].Name.ToUpper() ) );
        }
        sbMaps.Append( LabelPrefix );
        sbMaps.AppendLine( "MAP_EXTRA_DATA_LIST_HI" );
        for ( int i = 0; i < exportMaps.Count; ++i )
        {
          sbMaps.Append( DataByteDirective );
          sbMaps.Append( ' ' );
          sbMaps.AppendLine( ">" + LabelPrefix + "MAP_EXTRA_DATA_" + NormalizeAsLabel( exportMaps[i].Name.ToUpper() ) );
        }
        sbMaps.AppendLine();
      }

      // Marker Tables
      AppendMarkerGlobalTables( sbMaps, LabelPrefix, DataByteDirective, Settings.Assembly.ExportHex );

      for ( int i = 0; i < exportMaps.Count; ++i )
      {
        var map = exportMaps[i];

        sbMaps.Append( LabelPrefix );
        sbMaps.AppendLine( "MAP_" + NormalizeAsLabel( map.Name.ToUpper() ) );

        GR.Memory.ByteBuffer mapDataBuffer = new GR.Memory.ByteBuffer();
        GR.Memory.ByteBuffer mapColorBuffer = new GR.Memory.ByteBuffer();
        int     exportWidth = map.Tiles.Width;
        int     exportHeight = map.Tiles.Height;

        if ( Settings.Assembly.ExportMapAsCharAndColors )
        {
          exportWidth = 0;
          exportHeight = 0;
          for ( int y = 0; y < map.Tiles.Height; ++y )
          {
            for ( int x = 0; x < map.Tiles.Width; ++x )
            {
              int tileIndex = GetExportTileIndex( map, map.Tiles[x, y] );
              if ( ( tileIndex >= 0 )
              &&   ( tileIndex < CharsetOf( map ).Tiles.Count ) )
              {
                var tile = CharsetOf( map ).Tiles[tileIndex];
                if ( x * map.TileSpacingX + tile.Chars.Width > exportWidth )
                {
                  exportWidth = x * map.TileSpacingX + tile.Chars.Width;
                }
                if ( y * map.TileSpacingY + tile.Chars.Height > exportHeight )
                {
                  exportHeight = y * map.TileSpacingY + tile.Chars.Height;
                }
              }
            }
          }
          if ( exportWidth == 0 )
          {
             exportWidth = map.Tiles.Width * map.TileSpacingX;
          }
          if ( exportHeight == 0 )
          {
             exportHeight = map.Tiles.Height * map.TileSpacingY;
          }
          mapDataBuffer.Resize( (uint)( exportWidth * exportHeight ) );
          if ( Settings.Assembly.ExportMapColors )
          {
            mapColorBuffer.Resize( (uint)( exportWidth * exportHeight ) );
          }
          for ( int y = 0; y < map.Tiles.Height; ++y )
          {
            for ( int x = 0; x < map.Tiles.Width; ++x )
            {
              int tileIndex = GetExportTileIndex( map, map.Tiles[x, y] );
              if ( ( tileIndex >= 0 )
              &&   ( tileIndex < CharsetOf( map ).Tiles.Count )
              &&   ( tileIndex != Settings.Assembly.EmptyTileIndex ) )
              {
                var tile = CharsetOf( map ).Tiles[tileIndex];
                for ( int ty = 0; ty < tile.Chars.Height; ++ty )
                {
                  for ( int tx = 0; tx < tile.Chars.Width; ++tx )
                  {
                    int finalX = x * map.TileSpacingX + tx;
                    int finalY = y * map.TileSpacingY + ty;

                    if ( ( finalX < exportWidth )
                    &&   ( finalY < exportHeight ) )
                    {
                      int offset = 0;
                      if ( Vertical )
                      {
                        offset = finalX * exportHeight + finalY;
                      }
                      else
                      {
                        offset = finalX + finalY * exportWidth;
                      }

                      mapDataBuffer.SetU8At( offset, tile.Chars[tx, ty].Character );
                      if ( Settings.Assembly.ExportMapColors )
                      {
                        mapColorBuffer.SetU8At( offset, tile.Chars[tx, ty].Color );
                      }
                    }
                  }
                }
              }
            }
          }
        }
        else
        {
          mapDataBuffer.Resize( (uint)( exportWidth * exportHeight ) );
          if ( Vertical )
          {
            for ( int y = 0; y < map.Tiles.Height; ++y )
            {
              for ( int x = 0; x < map.Tiles.Width; ++x )
              {
                mapDataBuffer.SetU8At( x * map.Tiles.Height + y, (byte)GetExportTileIndex( map, map.Tiles[x, y] ) );
              }
            }
          }
          else
          {
            for ( int y = 0; y < map.Tiles.Height; ++y )
            {
              for ( int x = 0; x < map.Tiles.Width; ++x )
              {
                mapDataBuffer.SetU8At( x + y * map.Tiles.Width, (byte)GetExportTileIndex( map, map.Tiles[x, y] ) );
              }
            }
          }
        }
        sbMaps.Append( DataByteDirective );
        if ( !DataByteDirective.EndsWith( " " ) )
        {
          sbMaps.Append( ' ' );
        }
        sbMaps.Append( "$" );
        sbMaps.Append( ( (byte)exportWidth ).ToString( "X2" ) );
        sbMaps.Append( ", $" );
        sbMaps.Append( ( (byte)exportHeight ).ToString( "X2" ) );
        if ( !string.IsNullOrEmpty( CommentChars ) )
        {
          sbMaps.Append( ' ' );
          sbMaps.Append( CommentChars );
          if ( !CommentChars.EndsWith( " " ) )
          {
            sbMaps.Append( ' ' );
          }
          sbMaps.Append( "map width, height" );
        }
        sbMaps.AppendLine();
        sbMaps.AppendLine();
        sbMaps.Append( Util.ToASMData( mapDataBuffer, WrapData, WrapByteCount, DataByteDirective ) );
        if ( ( Settings.Assembly.ExportMapAsCharAndColors )
        &&   ( Settings.Assembly.ExportMapColors ) )
        {
          sbMaps.AppendLine();
          sbMaps.Append( LabelPrefix );
          sbMaps.AppendLine( "MAP_" + NormalizeAsLabel( map.Name.ToUpper() ) + "_COLOR" );
          sbMaps.Append( Util.ToASMData( mapColorBuffer, WrapData, WrapByteCount, DataByteDirective ) );
        }
        if ( Settings.Assembly.ExportPassableBitfields )
        {
          sbMaps.Append( LabelPrefix );
          sbMaps.AppendLine( "MAP_" + NormalizeAsLabel( map.Name.ToUpper() ) + "_PASSABLE_BITS" );

           bool[] passable = new bool[exportWidth * exportHeight];
           for ( int idx = 0; idx < passable.Length; ++idx )
           {
             passable[idx] = true;
           }
           for ( int ty = 0; ty < map.Tiles.Height; ++ty )
           {
             for ( int tx = 0; tx < map.Tiles.Width; ++tx )
             {
               int tileIndex = GetExportTileIndex( map, map.Tiles[tx, ty] );
               if ( ( tileIndex >= 0 )
               &&   ( tileIndex < CharsetOf( map ).Tiles.Count )
               &&   ( !CharsetOf( map ).Tiles[tileIndex].Passable ) )
               {
                 var tile = CharsetOf( map ).Tiles[tileIndex];
                 for ( int cy = 0; cy < tile.Chars.Height; ++cy )
                 {
                   for ( int cx = 0; cx < tile.Chars.Width; ++cx )
                   {
                     int px = tx * map.TileSpacingX + cx;
                     int py = ty * map.TileSpacingY + cy;
                     if ( ( px < exportWidth )
                     &&   ( py < exportHeight ) )
                     {
                       passable[py * exportWidth + px] = false;
                     }
                   }
                 }
               }
             }
           }

           // Per-character one-way "blocked" override: anywhere the
           // user marked a char as blocked, force it impassable in the
           // bitfield. (false in CharBlockedOverrides means "no
           // override" — the per-tile loop above is already authoritative
           // for those.) This is the only way to flip false → in the
           // exported bits; it cannot turn an impassable char passable.
           if ( ( map.CharBlockedOverrides.Width  > 0 )
           &&   ( map.CharBlockedOverrides.Height > 0 ) )
           {
             int ovW = System.Math.Min( map.CharBlockedOverrides.Width,  exportWidth );
             int ovH = System.Math.Min( map.CharBlockedOverrides.Height, exportHeight );
             for ( int cy = 0; cy < ovH; ++cy )
             {
               for ( int cx = 0; cx < ovW; ++cx )
               {
                 if ( map.CharBlockedOverrides[cx, cy] )
                 {
                   passable[cy * exportWidth + cx] = false;
                 }
               }
             }
           }

           GR.Memory.ByteBuffer bitfieldData = new GR.Memory.ByteBuffer();
           for ( int y = 0; y < exportHeight; ++y )
           {
             int     currentX = 0;
             while ( currentX < exportWidth )
             {
               byte   bits = 0;
               for ( int j = 0; j < 8; ++j )
               {
                 if ( ( currentX + j < exportWidth )
                 &&   ( passable[y * exportWidth + currentX + j] ) )
                 {
                   bits |= (byte)( 1 << ( 7 - j ) );
                 }
               }
               bitfieldData.AppendU8( bits );
               currentX += 8;
             }
           }
 
           if ( Settings.Assembly.ExportPassableBitfieldsAsBinary )
           {
             int bytesPerLine = WrapData ? WrapByteCount : int.MaxValue;
             int bytesWritten = 0;
             while ( bytesWritten < bitfieldData.Length )
             {
                int bytesToOutput = Math.Min( bytesPerLine, (int)bitfieldData.Length - bytesWritten );
                
                sbMaps.Append( DataByteDirective );
                for ( int k = 0; k < bytesToOutput; ++k )
                {
                  if ( k > 0 ) sbMaps.Append( "," );
                  sbMaps.Append( " %" + Convert.ToString( bitfieldData.ByteAt( bytesWritten + k ), 2 ).PadLeft( 8, '0' ) );
                }
                sbMaps.AppendLine();
                bytesWritten += bytesToOutput;
             }
           }
           else
           {
             sbMaps.Append( Util.ToASMData( bitfieldData, WrapData, WrapByteCount, DataByteDirective ) );
           }
        }

        if ( hasExtraData )
        //&&   ( map.ExtraDataText.Length > 0 ) )
        {
          sbMaps.AppendLine( ";extra data" );
          sbMaps.Append( LabelPrefix );
          sbMaps.AppendLine( "MAP_EXTRA_DATA_" + NormalizeAsLabel( map.Name.ToUpper() ) );

          // clean extra data
          GR.Memory.ByteBuffer    extraData = new GR.Memory.ByteBuffer();
          string[]  lines = map.ExtraDataText.Split( new string[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries );
          foreach ( string line in lines )
          {
            string    tempLine = line.Trim().Replace( " ", "" );
            if ( ( !tempLine.StartsWith( ";" ) )
            &&   ( !tempLine.StartsWith( "#" ) )
            &&   ( !tempLine.StartsWith( "//" ) ) )
            {
              extraData.AppendHex( tempLine );
            }
          }

          sbMaps.Append( Util.ToASMData( extraData, WrapData, WrapByteCount, DataByteDirective ) );
          sbMaps.AppendLine();
        }
      }

      MapData = sbMaps.ToString();
      return true;
    }



    /// <summary>
    /// Label as an identifier: diacritics stripped, every other character
    /// that is not a letter, digit or underscore replaced by "_". The one
    /// sanitizer behind every exported label (sidecars, custom exports).
    /// </summary>
    public static string NormalizeAsLabel( string Label )
    {
      StringBuilder   sb = new StringBuilder();

      // remove diacritics
      string normalizedString = Label.Normalize( NormalizationForm.FormD );

      foreach ( var c in normalizedString )
      {
        if ( CharUnicodeInfo.GetUnicodeCategory( c ) == UnicodeCategory.NonSpacingMark )
        {
          continue;
        }
        if ( ( !char.IsDigit( c ) )
        &&   ( !char.IsLetter( c ) )
        &&   ( c != '_' ) )
        {
          sb.Append( '_' );
        }
        else
        {
          sb.Append( c );
        }
      }
      return sb.ToString();
    }



    public bool ExportMapExtraDataAsAssembly( out string MapData, string LabelPrefix, bool WrapData, int WrapByteCount, string DataByteDirective )
    {
      // Maps flagged "not exported" are skipped — same rule as the game binary.
      var exportMaps = ExportedMaps();
      bool hasExtraData = false;
      foreach ( var map in exportMaps )
      {
        if ( map.ExtraDataText.Length > 0 )
        {
          hasExtraData = true;
          break;
        }
      }

      StringBuilder sbMaps = new StringBuilder();

      sbMaps.Append( LabelPrefix );
      sbMaps.Append( "NUM_MAPS = " );
      sbMaps.AppendLine( exportMaps.Count.ToString() );

      if ( hasExtraData )
      {
        sbMaps.Append( LabelPrefix );
        sbMaps.AppendLine( "MAP_EXTRA_DATA_LIST_LO" );
        for ( int i = 0; i < exportMaps.Count; ++i )
        {
          sbMaps.Append( DataByteDirective );
          sbMaps.Append( ' ' );
          sbMaps.AppendLine( "<" + LabelPrefix + "MAP_EXTRA_DATA_" + NormalizeAsLabel( exportMaps[i].Name.ToUpper() ) );
        }
        sbMaps.Append( LabelPrefix );
        sbMaps.AppendLine( "MAP_EXTRA_DATA_LIST_HI" );
        for ( int i = 0; i < exportMaps.Count; ++i )
        {
          sbMaps.Append( DataByteDirective );
          sbMaps.Append( ' ' );
          sbMaps.AppendLine( ">" + LabelPrefix + "MAP_EXTRA_DATA_" + NormalizeAsLabel( exportMaps[i].Name.ToUpper() ) );
        }
        sbMaps.AppendLine();
      }


      for ( int i = 0; i < exportMaps.Count; ++i )
      {
        var map = exportMaps[i];

        if ( hasExtraData )
        //&&   ( map.ExtraDataText.Length > 0 ) )
        {
          sbMaps.AppendLine( ";extra data" );
          sbMaps.Append( LabelPrefix );
          sbMaps.AppendLine( "MAP_EXTRA_DATA_" + NormalizeAsLabel( map.Name.ToUpper() ) );

          // clean extra data
          GR.Memory.ByteBuffer    extraData = new GR.Memory.ByteBuffer();
          string[]  lines = map.ExtraDataText.Split( new string[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries );
          foreach ( string line in lines )
          {
            string    tempLine = line.Trim().Replace( " ", "" );
            if ( ( !tempLine.StartsWith( ";" ) )
            &&   ( !tempLine.StartsWith( "#" ) )
            &&   ( !tempLine.StartsWith( "//" ) ) )
            {
              extraData.AppendHex( tempLine );
            }
          }



          sbMaps.Append( Util.ToASMData( extraData, WrapData, WrapByteCount, DataByteDirective ) );
          sbMaps.AppendLine();
        }

        // Markers
        AppendMarkerMapData( sbMaps, map, i, LabelPrefix, DataByteDirective, Settings.Assembly.ExportHex );
      }

      MapData = sbMaps.ToString();
      return true;
    }



    internal void ExportTilesAsBuffer( bool RowByRow, out GR.Memory.ByteBuffer TileData, int CharsetIndex = 0 )
    {
      // Tile library of ONE charset (default: charset 0). Map-based exports
      // resolve tiles per map through CharsetOf( map ) instead.
      var tiles = CharsetAt( CharsetIndex ).Tiles;
      TileData = new GR.Memory.ByteBuffer();

      foreach ( Formats.MapProject.Tile tile in tiles )
      {
        if ( RowByRow )
        {
          for ( int j = 0; j < tile.Chars.Height; ++j )
          {
            for ( int i = 0; i < tile.Chars.Width; ++i )
            {
              TileData.AppendU8( (byte)tile.Chars[i, j].Character );
              TileData.AppendU8( (byte)tile.Chars[i, j].Color );
            }
          }
        }
        else
        {
          for ( int i = 0; i < tile.Chars.Width; ++i )
          {
            for ( int j = 0; j < tile.Chars.Height; ++j )            
            {
              TileData.AppendU8( (byte)tile.Chars[i, j].Character );
              TileData.AppendU8( (byte)tile.Chars[i, j].Color );
            }
          }
        }
      }
    }



    /// <summary>
    /// Fan a map's markers out for the game-binary export: each marker becomes
    /// one 1x1 marker per character cell of its Width x Height footprint, every
    /// copy carrying the original's properties at that cell's (X,Y). Width and
    /// Height themselves are never written to the binary. Markers can't overlap
    /// in the editor, so no two expanded cells collide.
    /// </summary>
    private static List<Marker> ExpandMarkers( Map map )
    {
      var expanded = new List<Marker>();
      foreach ( var marker in map.Markers )
      {
        int w = ( marker.Width < 1 ) ? 1 : marker.Width;
        int h = ( marker.Height < 1 ) ? 1 : marker.Height;
        for ( int dy = 0; dy < h; ++dy )
        {
          for ( int dx = 0; dx < w; ++dx )
          {
            expanded.Add( new Marker
            {
              X         = marker.X + dx,
              Y         = marker.Y + dy,
              Type      = marker.Type,
              Name      = marker.Name,
              Value1    = marker.Value1,
              Value2    = marker.Value2,
              Value3    = marker.Value3,
              Value4    = marker.Value4,
              Enabled   = marker.Enabled,
              Triggered = marker.Triggered,
              AutoDisableGroupAfterTrigger = marker.AutoDisableGroupAfterTrigger,
              GroupId   = marker.GroupId,
              LinkToID  = marker.LinkToID,
              LinkID    = marker.LinkID
              // Width/Height stay at the 1x1 default — these are leaf records.
            } );
          }
        }
      }
      return expanded;
    }



    /// <summary>
    /// Flatten a map's editor tile layers into a single tile grid + per-char
    /// colour grid for export. For each tile cell, the TOPMOST layer with a tile
    /// (index >= 0) wins; that layer also contributes the colour override for the
    /// cell's character block. Empty cells (no layer has a tile) become -1, which
    /// the export's GetExportTileIndex/skip logic treats as "no tile". Passability
    /// is whole-map (Map.CharBlockedOverrides) and is NOT flattened here. For a
    /// single-layer map this returns the Background grids unchanged, so exports
    /// stay byte-identical.
    /// </summary>
    public static void FlattenLayers( Map map, out GR.Game.Layer<int> Tiles, out GR.Game.Layer<int> ColorOverrides )
    {
      int w        = map.Tiles.Width;
      int h        = map.Tiles.Height;
      int spacingX = map.TileSpacingX;
      int spacingY = map.TileSpacingY;
      int charW    = w * spacingX;
      int charH    = h * spacingY;

      Tiles = new GR.Game.Layer<int>();
      Tiles.Resize( w, h );
      ColorOverrides = new GR.Game.Layer<int>();
      ColorOverrides.Resize( charW, charH );
      for ( int j = 0; j < h; ++j )
      {
        for ( int i = 0; i < w; ++i )
        {
          Tiles[i, j] = -1;
        }
      }
      for ( int j = 0; j < charH; ++j )
      {
        for ( int i = 0; i < charW; ++i )
        {
          ColorOverrides[i, j] = -1;
        }
      }

      for ( int ty = 0; ty < h; ++ty )
      {
        for ( int tx = 0; tx < w; ++tx )
        {
          // Topmost layer wins this cell.
          for ( int li = map.Layers.Count - 1; li >= 0; --li )
          {
            var lay = map.Layers[li];
            if ( ( tx >= lay.Tiles.Width ) || ( ty >= lay.Tiles.Height ) ) continue;
            int idx = lay.Tiles[tx, ty];
            if ( idx < 0 ) continue;                 // transparent on this layer
            Tiles[tx, ty] = idx;
            // The winning layer also supplies the colour overrides for this
            // tile cell's character block.
            for ( int cy = 0; cy < spacingY; ++cy )
            {
              for ( int cx = 0; cx < spacingX; ++cx )
              {
                int ccx = tx * spacingX + cx;
                int ccy = ty * spacingY + cy;
                if ( ( ccx < charW ) && ( ccy < charH )
                &&   ( ccx < lay.TileColorOverrides.Width )
                &&   ( ccy < lay.TileColorOverrides.Height ) )
                {
                  ColorOverrides[ccx, ccy] = lay.TileColorOverrides[ccx, ccy];
                }
              }
            }
            break;
          }
        }
      }
    }



    /// <summary>
    /// The maps every all-maps export enumerates: project order, minus the
    /// ones flagged "Map not exported". Export indices are positions in THIS
    /// list — excluding a map shifts every later map's index down (no
    /// placeholder slots).
    /// </summary>
    public List<Map> ExportedMaps()
    {
      var result = new List<Map>();
      foreach ( var map in Maps )
      {
        if ( !map.NotExported )
        {
          result.Add( map );
        }
      }
      return result;
    }



    /// <summary>
    /// The charsets every all-charsets export enumerates: list order, minus
    /// the ones without ExportEnabled. Exported (compacted) charset indices
    /// are positions in THIS list — same rule as ExportedMaps().
    /// </summary>
    public List<MapCharset> ExportedCharsets()
    {
      var result = new List<MapCharset>();
      foreach ( var cs in Charsets )
      {
        if ( cs.ExportEnabled )
        {
          result.Add( cs );
        }
      }
      return result;
    }



    /// <summary>Compacted export index of a charset, or -1 when out of range or not exported.</summary>
    public int ExportCharsetIndex( int CharsetIndex )
    {
      if ( ( CharsetIndex < 0 )
      ||   ( CharsetIndex >= Charsets.Count ) )
      {
        return -1;
      }
      return ExportedCharsets().IndexOf( Charsets[CharsetIndex] );
    }



    /// <summary>Compacted index of the map's charset, or -1 when that charset is not exported.</summary>
    public int ExportedCharsetIndex( Map map )
    {
      return ExportedCharsets().IndexOf( CharsetOf( map ) );
    }



    // ---- Multi-charset game-binary export helpers ---------------------------

    /// <summary>File-relative pointers of one charset's tile section in the game binary.</summary>
    private struct TileSectionPointers
    {
      public int    TileCount;
      public ushort TilesWidth;
      public ushort TilesHeight;
      public ushort TilesFlags;
      public ushort TileCharOffLo;
      public ushort TileCharOffHi;
      public ushort TileColorOffLo;
      public ushort TileColorOffHi;
    }



    /// <summary>
    /// Appends one charset's tile section (widths, heights, flags, the four
    /// lo/hi offset tables, then the char and color blobs) and returns where
    /// everything landed. Static on purpose: it depends only on the tile list,
    /// and it runs once per exported charset.
    /// </summary>
    private static TileSectionPointers WriteTileSection( GR.Memory.ByteBuffer buf, List<Tile> tiles )
    {
      var p = new TileSectionPointers();
      p.TileCount = tiles.Count;

      p.TilesWidth = (ushort)buf.Length;
      for ( int t = 0; t < tiles.Count; ++t )
      {
        buf.AppendU8( (byte)tiles[t].Chars.Width );
      }
      p.TilesHeight = (ushort)buf.Length;
      for ( int t = 0; t < tiles.Count; ++t )
      {
        buf.AppendU8( (byte)tiles[t].Chars.Height );
      }
      // Only bit 0 (passable) is used; NotExportedOnMap and GroupId stay editor-side.
      p.TilesFlags = (ushort)buf.Length;
      for ( int t = 0; t < tiles.Count; ++t )
      {
        buf.AppendU8( (byte)( tiles[t].Passable ? 1 : 0 ) );
      }

      var charBlobs = new List<GR.Memory.ByteBuffer>();
      var colorBlobs = new List<GR.Memory.ByteBuffer>();
      for ( int t = 0; t < tiles.Count; ++t )
      {
        var tile = tiles[t];
        var charBlob = new GR.Memory.ByteBuffer();
        var colorBlob = new GR.Memory.ByteBuffer();
        for ( int y = 0; y < tile.Chars.Height; ++y )
        {
          for ( int x = 0; x < tile.Chars.Width; ++x )
          {
            charBlob.AppendU8( tile.Chars[x, y].Character );
            colorBlob.AppendU8( tile.Chars[x, y].Color );
          }
        }
        charBlobs.Add( charBlob );
        colorBlobs.Add( colorBlob );
      }

      // Offset tables — placeholders patched once the data positions are known.
      int charLoPos = (int)buf.Length;
      p.TileCharOffLo = (ushort)charLoPos;
      for ( int t = 0; t < tiles.Count; ++t )
      {
        buf.AppendU8( 0 );
      }
      int charHiPos = (int)buf.Length;
      p.TileCharOffHi = (ushort)charHiPos;
      for ( int t = 0; t < tiles.Count; ++t )
      {
        buf.AppendU8( 0 );
      }
      int colorLoPos = (int)buf.Length;
      p.TileColorOffLo = (ushort)colorLoPos;
      for ( int t = 0; t < tiles.Count; ++t )
      {
        buf.AppendU8( 0 );
      }
      int colorHiPos = (int)buf.Length;
      p.TileColorOffHi = (ushort)colorHiPos;
      for ( int t = 0; t < tiles.Count; ++t )
      {
        buf.AppendU8( 0 );
      }

      // Char data (concatenated); every table entry is a file-relative offset.
      int charDataStart = (int)buf.Length;
      int running = 0;
      for ( int t = 0; t < tiles.Count; ++t )
      {
        int absAddr = charDataStart + running;
        buf.SetU8At( charLoPos + t, (byte)( absAddr & 0xFF ) );
        buf.SetU8At( charHiPos + t, (byte)( ( absAddr >> 8 ) & 0xFF ) );
        running += (int)charBlobs[t].Length;
      }
      for ( int t = 0; t < tiles.Count; ++t )
      {
        buf.Append( charBlobs[t] );
      }

      // Color data (concatenated).
      int colorDataStart = (int)buf.Length;
      running = 0;
      for ( int t = 0; t < tiles.Count; ++t )
      {
        int absAddr = colorDataStart + running;
        buf.SetU8At( colorLoPos + t, (byte)( absAddr & 0xFF ) );
        buf.SetU8At( colorHiPos + t, (byte)( ( absAddr >> 8 ) & 0xFF ) );
        running += (int)colorBlobs[t].Length;
      }
      for ( int t = 0; t < tiles.Count; ++t )
      {
        buf.Append( colorBlobs[t] );
      }
      return p;
    }



    /// <summary>Display name for messages and combos: DisplayName, else "Charset N".</summary>
    public string CharsetDisplayNameOf( MapCharset Charset )
    {
      if ( ( Charset != null )
      &&   ( !string.IsNullOrEmpty( Charset.DisplayName ) ) )
      {
        return Charset.DisplayName;
      }
      int index = Charsets.IndexOf( Charset );
      return "Charset " + ( ( index < 0 ) ? "?" : index.ToString() );
    }



    /// <summary>Display name of the charset at Index ("Charset N" when unnamed or out of range).</summary>
    public string CharsetDisplayNameAt( int Index )
    {
      if ( ( Index < 0 )
      ||   ( Index >= Charsets.Count ) )
      {
        return "Charset " + Index;
      }
      return CharsetDisplayNameOf( Charsets[Index] );
    }



    /// <summary>One standalone charset file the assembly export writes (the game-binary export uses StandaloneCharsetFile).</summary>
    public class CharsetExportFile
    {
      /// <summary>Index in Charsets (editor order).</summary>
      public int                  CharsetIndex = 0;
      /// <summary>Position in ExportedStandaloneCharsets().</summary>
      public int                  ExportIndex = 0;
      /// <summary>StandaloneCharsetFileName( Charset ), no directory.</summary>
      public string               FileName = "";
      /// <summary>CharacterData() [+ the 2-byte load address when requested].</summary>
      public GR.Memory.ByteBuffer Data = null;
    }



    /// <summary>
    /// One entry per export-checked STANDALONE charset with an exported
    /// filename, in list order (a map charset ships with its maps and has no
    /// file of its own). Data honours CharsetProject.ExportNumCharacters
    /// (CharacterData). Duplicate names are NOT collapsed
    /// (GetCharsetFileWarnings reports them; the last writer wins on disk).
    /// The export forms only write the files.
    /// </summary>
    public List<CharsetExportFile> BuildCharsetExportFiles( bool PrefixLoadAddress, ushort LoadAddress )
    {
      var result = new List<CharsetExportFile>();
      var exported = ExportedStandaloneCharsets();
      for ( int e = 0; e < exported.Count; ++e )
      {
        var cs = exported[e];
        string fileName = StandaloneCharsetFileName( cs );
        if ( fileName.Length == 0 )
        {
          continue;
        }
        var data = cs.Charset.CharacterData();
        if ( PrefixLoadAddress )
        {
          var prefixed = new GR.Memory.ByteBuffer();
          prefixed.AppendU16( LoadAddress );
          prefixed.Append( data );
          data = prefixed;
        }
        result.Add( new CharsetExportFile()
        {
          CharsetIndex = Charsets.IndexOf( cs ),
          ExportIndex  = e,
          FileName     = fileName,
          Data         = data
        } );
      }
      return result;
    }



    /// <summary>
    /// The standalone charset file problems as the assembly export's Yes/No
    /// warnings (the game-binary export aborts on the same list): see
    /// GetStandaloneCharsetExportErrors.
    /// </summary>
    public List<string> GetCharsetFileWarnings()
    {
      return GetStandaloneCharsetExportErrors( null );
    }



    // ---- Standalone charsets (UI / menus): exported under their own file name

    /// <summary>
    /// The file a standalone charset exports under: its ExportName as typed
    /// when that has an extension, else with ".bin" appended. "" for a map
    /// charset (it has no file of its own) and for an empty name.
    /// </summary>
    public static string StandaloneCharsetFileName( MapCharset Charset )
    {
      if ( ( Charset == null )
      ||   ( !Charset.Standalone )
      ||   ( string.IsNullOrWhiteSpace( Charset.ExportName ) ) )
      {
        return "";
      }
      string name = Charset.ExportName.Trim();
      return HasFileExtension( name ) ? name : name + ".bin";
    }



    /// <summary>Whether a file name carries an extension: a dot with something after it, not at the start.</summary>
    private static bool HasFileExtension( string FileName )
    {
      int dot = FileName.LastIndexOf( '.' );
      return ( dot > 0 ) && ( dot < FileName.Length - 1 );
    }



    /// <summary>
    /// The compressed copy's name for a charset file: the extension replaced
    /// by - or, without one, followed by - the compressor's: ui.bin -> ui.zx0.
    /// </summary>
    public static string CompressedFileNameFor( string FileName, string CompressorExtension )
    {
      string name = ( FileName ?? "" ).Trim();
      string ext  = ( CompressorExtension ?? "" ).Trim();
      if ( ( ext.Length > 0 )
      &&   ( !ext.StartsWith( "." ) ) )
      {
        ext = "." + ext;
      }
      if ( HasFileExtension( name ) )
      {
        name = name.Substring( 0, name.LastIndexOf( '.' ) );
      }
      return name + ext;
    }



    /// <summary>The file extension a compressor's output gets (the compressed copies of standalone charset files): ZX0 -> ".zx0".</summary>
    public static string CompressorFileExtension( string Compressor )
    {
      string name = ( Compressor ?? "" ).Trim();
      switch ( name.ToUpperInvariant() )
      {
        case "ZX0":
        case "":
          return ".zx0";
        default:
          return "." + name.ToLowerInvariant();
      }
    }



    /// <summary>The standalone charsets with "Export character set" checked, in list order - the ones that write a file.</summary>
    public List<MapCharset> ExportedStandaloneCharsets()
    {
      var result = new List<MapCharset>();
      foreach ( var cs in Charsets )
      {
        if ( ( cs.Standalone )
        &&   ( cs.ExportEnabled ) )
        {
          result.Add( cs );
        }
      }
      return result;
    }



    /// <summary>Whether any standalone charset file would be written (export-checked and named).</summary>
    public bool HasStandaloneCharsetFiles()
    {
      foreach ( var cs in ExportedStandaloneCharsets() )
      {
        if ( StandaloneCharsetFileName( cs ).Length > 0 )
        {
          return true;
        }
      }
      return false;
    }



    /// <summary>One standalone charset file the game-binary export writes.</summary>
    public class StandaloneCharsetFile
    {
      public MapCharset           Charset = null;
      /// <summary>Index in Charsets (editor order).</summary>
      public int                  CharsetIndex = 0;
      /// <summary>StandaloneCharsetFileName( Charset ), no directory.</summary>
      public string               FileName = "";
      /// <summary>CharacterData(); the writer prefixes the load address like the numbered files.</summary>
      public GR.Memory.ByteBuffer Data = null;
    }



    /// <summary>
    /// The files of the export-checked standalone charsets, each under its
    /// StandaloneCharsetFileName, in list order. Unnamed ones are left out -
    /// GetStandaloneCharsetExportErrors reports them, run it first.
    /// </summary>
    public List<StandaloneCharsetFile> BuildStandaloneCharsetFiles()
    {
      var result = new List<StandaloneCharsetFile>();
      foreach ( var cs in ExportedStandaloneCharsets() )
      {
        string name = StandaloneCharsetFileName( cs );
        if ( name.Length == 0 )
        {
          continue;
        }
        result.Add( new StandaloneCharsetFile()
        {
          Charset      = cs,
          CharsetIndex = Charsets.IndexOf( cs ),
          FileName     = name,
          Data         = cs.Charset.CharacterData()
        } );
      }
      return result;
    }



    /// <summary>
    /// What stops the standalone charset files from being written: a
    /// standalone charset with "Export character set" checked but no exported
    /// filename, a name with characters a file name cannot hold, two files on
    /// one name (case-insensitive - Windows; with CompressorExtension the
    /// compressed copies count too: ui.bin and ui.dat both compress to
    /// ui.zx0), and a name already ending in the compressor's extension (its
    /// compressed copy would overwrite it). Clashes with the numbered per-map
    /// files are the game-binary form's. That export aborts on this list; the
    /// assembly export shows it as warnings.
    /// </summary>
    public List<string> GetStandaloneCharsetExportErrors( string CompressorExtension = null )
    {
      var errors = new List<string>();
      var taken  = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
      bool compressed = !string.IsNullOrEmpty( CompressorExtension );
      foreach ( var cs in ExportedStandaloneCharsets() )
      {
        string display = CharsetDisplayNameOf( cs );
        string name    = StandaloneCharsetFileName( cs );
        if ( name.Length == 0 )
        {
          errors.Add( "standalone character set '" + display + "' has 'Export character set' checked but no exported filename - type one on the Character Set tab or uncheck the export" );
          continue;
        }
        if ( name.IndexOfAny( System.IO.Path.GetInvalidFileNameChars() ) >= 0 )
        {
          errors.Add( "standalone character set '" + display + "': '" + name + "' is not a valid file name" );
          continue;
        }
        string owner = "standalone character set '" + display + "'";
        ClaimExportFileName( taken, name, owner, errors );
        if ( !compressed )
        {
          continue;
        }
        if ( name.EndsWith( CompressorExtension, StringComparison.OrdinalIgnoreCase ) )
        {
          errors.Add( owner + " exports to '" + name + "', which already ends in the compressor's extension " + CompressorExtension
                    + " - its compressed copy would overwrite it; give the file another extension" );
          continue;
        }
        ClaimExportFileName( taken, CompressedFileNameFor( name, CompressorExtension ), "the compressed copy of " + owner, errors );
      }
      return errors;
    }



    /// <summary>
    /// Warnings for the game-binary pre-export prompt (the export continues
    /// on Yes): the file-name warnings, no charset enabled at all, and maps
    /// bound to a charset that is not exported (they get charset index 0).
    /// </summary>
    public List<string> GetCharsetExportWarnings()
    {
      var warnings = GetCharsetFileWarnings();
      var exported = ExportedCharsets();
      if ( exported.Count == 0 )
      {
        warnings.Add( "no character set is enabled for export — the binary will contain no tile tables (charset_count = 0)" );
      }
      foreach ( var map in ExportedMaps() )
      {
        var cs = CharsetOf( map );
        if ( !exported.Contains( cs ) )
        {
          warnings.Add( "map " + ( Maps.IndexOf( map ) + 1 ) + " (" + map.Name + ") uses character set '" + CharsetDisplayNameOf( cs )
                      + "' which is not enabled for export — it will be written with charset index 0" );
        }
      }
      return warnings;
    }



    /// <summary>
    /// Placed entities whose type has no usable tile in their map's charset:
    /// no tile there at all (the record gets $FF) or a number past the end of
    /// that charset's library. One line per type and map, exported maps
    /// only. Warnings - the export still writes the number as it is.
    /// </summary>
    public List<string> GetEntityTileExportWarnings()
    {
      var warnings = new List<string>();
      foreach ( var map in ExportedMaps() )
      {
        var charset = CharsetOf( map );
        var reported = new HashSet<int>();
        foreach ( var entity in map.Entities )
        {
          if ( reported.Contains( entity.Type ) )
          {
            continue;
          }
          EntityType type = null;
          foreach ( var candidate in EntityTypes )
          {
            if ( candidate.ID == entity.Type )
            {
              type = candidate;
              break;
            }
          }
          if ( type == null )
          {
            continue;
          }
          int tile = charset.EntityTileOf( type );
          if ( tile < 0 )
          {
            reported.Add( entity.Type );
            warnings.Add( "entity type '" + type.Name + "' has no tile in character set '" + CharsetDisplayNameOf( charset )
                        + "' (map '" + map.Name + "') - its entities export tile $FF" );
          }
          else if ( tile >= charset.Tiles.Count )
          {
            reported.Add( entity.Type );
            warnings.Add( "entity type '" + type.Name + "' uses tile " + tile + ", but character set '" + CharsetDisplayNameOf( charset )
                        + "' (map '" + map.Name + "') has only " + charset.Tiles.Count + " tiles" );
          }
        }
      }
      return warnings;
    }



    /// <summary>
    /// Hard errors — what the byte layout cannot represent; the export aborts.
    /// (Before multiple charsets these counts wrapped silently to a byte.)
    /// </summary>
    public List<string> GetGameBinaryExportErrors()
    {
      var errors = new List<string>();
      var exported = ExportedCharsets();
      foreach ( var cs in exported )
      {
        if ( cs.Tiles.Count > 255 )
        {
          errors.Add( "character set '" + CharsetDisplayNameOf( cs ) + "' has " + cs.Tiles.Count + " tiles; tile counts are one byte (max 255)" );
        }
      }
      if ( exported.Count > 255 )
      {
        errors.Add( exported.Count + " character sets are enabled for export (max 255)" );
      }
      int mapCount = ExportedMaps().Count;
      if ( mapCount > 255 )
      {
        errors.Add( mapCount + " maps are exported (max 255)" );
      }
      return errors;
    }



    /// <summary>
    /// The "CHARSET DIRECTORY" block of the .def export log: one line per
    /// exported charset, read back from the binary itself.
    /// </summary>
    public static string DescribeGameBinaryCharsets( GR.Memory.ByteBuffer buf, MapProject project )
    {
      var names = new List<string>();
      foreach ( var cs in project.ExportedCharsets() )
      {
        names.Add( string.IsNullOrWhiteSpace( cs.ExportName ) ? "(no export name)" : cs.ExportName );
      }
      return DescribeGameBinaryCharsets( buf, names );
    }



    /// <summary>The same block with the directory entries named by CharsetNames (directory order).</summary>
    public static string DescribeGameBinaryCharsets( GR.Memory.ByteBuffer buf, List<string> CharsetNames )
    {
      const int HDR_CHARSET_COUNT     = 0x3E;
      const int HDR_CHARSET_DIRECTORY = 0x3F;
      const int RECORD_SIZE           = 15;
      var sb = new StringBuilder();
      int count = buf.ByteAt( HDR_CHARSET_COUNT );
      int directory = buf.UInt16At( HDR_CHARSET_DIRECTORY );
      sb.AppendLine( "--- CHARSET DIRECTORY (" + count + " character set(s), " + RECORD_SIZE + " bytes per record, at $" + directory.ToString( "X4" ) + ") ---" );
      for ( int c = 0; c < count; ++c )
      {
        int rec = directory + c * RECORD_SIZE;
        string name = ( ( CharsetNames != null ) && ( c < CharsetNames.Count ) ) ? CharsetNames[c] : "?";
        sb.Append( "$" + rec.ToString( "X4" ) + ": charset " + c + " '" + name + "' tile_count=" + buf.ByteAt( rec ) );
        sb.Append( " width->$" + buf.UInt16At( rec + 1 ).ToString( "X4" ) );
        sb.Append( " height->$" + buf.UInt16At( rec + 3 ).ToString( "X4" ) );
        sb.Append( " flags->$" + buf.UInt16At( rec + 5 ).ToString( "X4" ) );
        sb.Append( " char_lo->$" + buf.UInt16At( rec + 7 ).ToString( "X4" ) );
        sb.Append( " char_hi->$" + buf.UInt16At( rec + 9 ).ToString( "X4" ) );
        sb.Append( " color_lo->$" + buf.UInt16At( rec + 11 ).ToString( "X4" ) );
        sb.Append( " color_hi->$" + buf.UInt16At( rec + 13 ).ToString( "X4" ) );
        if ( c == 0 )
        {
          sb.Append( "  (mirrored by the legacy header fields $01 / $04..$10)" );
        }
        sb.AppendLine();
      }
      return sb.ToString();
    }



    private static void AppendSidecarPrefix( StringBuilder sb, string UserPrefix )
    {
      if ( !string.IsNullOrEmpty( UserPrefix ) )
      {
        sb.AppendLine( UserPrefix );
        if ( !UserPrefix.EndsWith( "\n" ) )
        {
          sb.AppendLine();
        }
      }
    }



    /// <summary>De-duplicates a label with _2, _3 ... and registers the result too.</summary>
    private static string UniqueLabel( Dictionary<string, int> UsedLabels, string Label )
    {
      if ( UsedLabels.ContainsKey( Label ) )
      {
        int subIndex = UsedLabels[Label] + 1;
        UsedLabels[Label] = subIndex;
        Label += "_" + subIndex;
      }
      if ( !UsedLabels.ContainsKey( Label ) )
      {
        UsedLabels.Add( Label, 1 );
      }
      return Label;
    }



    public static string ExportNameWithoutExtension( string ExportName )
    {
      if ( string.IsNullOrWhiteSpace( ExportName ) )
      {
        return "";
      }
      try
      {
        return System.IO.Path.GetFileNameWithoutExtension( ExportName.Trim() );
      }
      catch ( Exception )
      {
        return ExportName.Trim();
      }
    }



    /// <summary>
    /// The CHARSET_INDEX_ label of every export-enabled charset that has an
    /// export name, de-duplicated with _2, _3 ... in compacted order - exactly
    /// what map_charsets.asm emits (it iterates this). Charsets without an
    /// export name or not enabled for export are absent.
    /// </summary>
    public Dictionary<MapCharset, string> CharsetIndexLabels()
    {
      var result = new Dictionary<MapCharset, string>();
      var usedLabels = new Dictionary<string, int>();
      foreach ( var cs in ExportedCharsets() )
      {
        string baseName = ExportNameWithoutExtension( cs.ExportName );
        if ( string.IsNullOrEmpty( baseName ) )
        {
          continue;
        }
        result[cs] = UniqueLabel( usedLabels, NormalizeAsLabel( baseName ).ToUpper() );
      }
      return result;
    }



    /// <summary>
    /// The MAP_ID_ label of every exported map whose name normalizes to
    /// something, de-duplicated with _2, _3 ... in exported order - exactly
    /// what map_names.asm emits (it iterates this). Maps not exported or
    /// without a usable name are absent.
    /// </summary>
    public Dictionary<Map, string> MapIdLabels()
    {
      var result = new Dictionary<Map, string>();
      var usedLabels = new Dictionary<string, int>();
      foreach ( var map in ExportedMaps() )
      {
        string label = NormalizeAsLabel( map.Name ?? "" ).ToUpper();
        if ( string.IsNullOrEmpty( label ) )
        {
          continue;
        }
        result[map] = UniqueLabel( usedLabels, label );
      }
      return result;
    }



    /// <summary>
    /// KickAssembler constants mapping each exported charset's export name to
    /// its COMPACTED index (the value in map_charset_index[] and the charset
    /// directory). Labels are CHARSET_INDEX_&lt;name without extension&gt;, sanitized
    /// like every other exported label and de-duplicated with _2, _3 ...
    /// (CHARSET_ alone would clash with nothing today; the map sidecar uses
    /// MAP_ID_ because MAP_ alone is taken - see GenerateMapLabelsAsm.)
    /// </summary>
    public string GenerateCharsetLabelsAsm( string UserPrefix = null )
    {
      var sb = new StringBuilder();
      AppendSidecarPrefix( sb, UserPrefix );
      sb.AppendLine( "// Auto-generated by C64Studio on game-binary export." );
      sb.AppendLine( "// Maps character-set export names to their compacted charset indices" );
      sb.AppendLine( "// (the values in map_charset_index[] and the charset directory)." );
      sb.AppendLine( "// Do not edit by hand — regenerated on every export." );
      sb.AppendLine();
      var exported = ExportedCharsets();
      if ( exported.Count == 0 )
      {
        sb.AppendLine( "// (no character set is enabled for export)" );
      }
      var labels = CharsetIndexLabels();
      for ( int i = 0; i < exported.Count; ++i )
      {
        var cs = exported[i];
        string label;
        if ( !labels.TryGetValue( cs, out label ) )
        {
          sb.AppendLine( "// index " + i + ": '" + CharsetDisplayNameOf( cs ) + "' has no export name — reference it by raw index." );
          continue;
        }
        sb.AppendLine( ".const CHARSET_INDEX_" + label.PadRight( 32 ) + " = " + i + "  // " + CharsetDisplayNameOf( cs ) );
      }
      bool anyDisabled = false;
      foreach ( var cs in Charsets )
      {
        if ( !cs.ExportEnabled )
        {
          if ( !anyDisabled )
          {
            sb.AppendLine();
            sb.AppendLine( "// Character sets not exported (enable 'Export character set' on the Character Set tab):" );
            anyDisabled = true;
          }
          sb.AppendLine( "// " + CharsetDisplayNameOf( cs ) );
        }
      }
      AppendCharsetModeConstants( sb );
      return sb.ToString();
    }



    /// <summary>
    /// The CHARSET_MODE_ constants of map_charsets.asm, so the loader knows
    /// which text mode each charset file wants: one per export-checked
    /// standalone charset, labelled from its exported filename like the
    /// CHARSET_INDEX_ constants, and one per exported map by map ID
    /// (CHARSET_MODE_MAP_0005 for the set in CHARSET_MAP_0005). Values are
    /// the TextCharMode numbers C64Studio stores.
    /// </summary>
    private void AppendCharsetModeConstants( StringBuilder sb )
    {
      sb.AppendLine();
      sb.AppendLine( "// Character set modes: " + (int)TextCharMode.COMMODORE_HIRES + " = Commodore hires, "
                   + (int)TextCharMode.COMMODORE_MULTICOLOR + " = Commodore multicolor, "
                   + (int)TextCharMode.COMMODORE_ECM + " = Commodore ECM" );
      sb.AppendLine( "// (C64Studio's TextCharMode values; the other machines' modes follow in that order)." );
      var usedLabels = new Dictionary<string, int>();
      foreach ( var cs in ExportedStandaloneCharsets() )
      {
        string fileName = StandaloneCharsetFileName( cs );
        if ( fileName.Length == 0 )
        {
          continue;
        }
        string baseLabel = NormalizeAsLabel( ExportNameWithoutExtension( fileName ) ).ToUpper();
        if ( baseLabel.Length == 0 )
        {
          baseLabel = "CHARSET_" + Charsets.IndexOf( cs );
        }
        string label = UniqueLabel( usedLabels, baseLabel );
        sb.AppendLine( ".const CHARSET_MODE_" + label.PadRight( 32 ) + " = " + (int)cs.Charset.Mode
                     + "  // standalone '" + CharsetDisplayNameOf( cs ) + "' (" + fileName + ")" );
      }
      foreach ( var map in ExportedMaps() )
      {
        if ( map.MapID < 0 )
        {
          continue;
        }
        var cs = CharsetOf( map );
        string label = "MAP_" + map.MapID.ToString( "D" + FILE_NAME_NUMBER_DIGITS );
        sb.AppendLine( ".const CHARSET_MODE_" + label.PadRight( 32 ) + " = " + (int)cs.Charset.Mode
                     + "  // map '" + map.Name + "' - '" + CharsetDisplayNameOf( cs ) + "'" );
      }
    }



    /// <summary>
    /// KickAssembler constants mapping each exported map's name to its map ID
    /// - the number in its per-map file names (MAP_%d.bin) and what door
    /// markers store. Labels are MAP_ID_&lt;name&gt; — not MAP_&lt;name&gt;, which the
    /// assembly map export already uses for its data labels — plus
    /// MAP_START_ID for the map the game begins on.
    /// </summary>
    public string GenerateMapLabelsAsm( string UserPrefix = null )
    {
      var sb = new StringBuilder();
      AppendSidecarPrefix( sb, UserPrefix );
      sb.AppendLine( "// Auto-generated by C64Studio on game-binary export." );
      sb.AppendLine( "// Maps map names to their map IDs — the number in each map's" );
      sb.AppendLine( "// file names (MAP_%d.bin) and what door markers store." );
      sb.AppendLine( "// Do not edit by hand — regenerated on every export." );
      sb.AppendLine();
      var exported = ExportedMaps();
      if ( exported.Count == 0 )
      {
        sb.AppendLine( "// (no map is exported)" );
      }
      var labels = MapIdLabels();
      foreach ( var map in exported )
      {
        string label;
        if ( !labels.TryGetValue( map, out label ) )
        {
          sb.AppendLine( "// map ID " + map.MapID + ": (no map name) — reference it by raw ID." );
          continue;
        }
        sb.AppendLine( ".const MAP_ID_" + label.PadRight( 32 ) + " = " + map.MapID + "  // " + map.Name );
      }
      var start = StartMapForExport();
      if ( start != null )
      {
        // The map the game begins on ("Set start map" on the Map tab), as a
        // map ID: with one file per map, the loader needs it before any map
        // file is loaded (each file's own start byte is 0).
        sb.AppendLine();
        sb.AppendLine( ".const MAP_START_ID = " + start.MapID + "  // " + start.Name );
      }
      bool anyExcluded = false;
      foreach ( var map in Maps )
      {
        if ( map.NotExported )
        {
          if ( !anyExcluded )
          {
            sb.AppendLine();
            sb.AppendLine( "// Maps not exported (flagged 'Map not exported'):" );
            anyExcluded = true;
          }
          sb.AppendLine( "// " + map.Name + " (map ID " + map.MapID + ")" );
        }
      }
      return sb.ToString();
    }



    public GR.Memory.ByteBuffer ExportAsGameBinary( bool ExportMarkers, bool ExportColors, bool ExportPassable )
    {
      List<string> ignored;
      return ExportAsGameBinary( ExportMarkers, ExportColors, ExportPassable, out ignored );
    }



    /// <summary>
    /// Returns null when a HARD error makes the binary unrepresentable
    /// (Errors lists them: a tile count, charset count or map count over 255,
    /// or a file over 65535 bytes — every pointer is 16-bit). Warnings never
    /// stop the export — see GetCharsetExportWarnings.
    /// </summary>
    public GR.Memory.ByteBuffer ExportAsGameBinary( bool ExportMarkers, bool ExportColors, bool ExportPassable, out List<string> Errors )
    {
      Errors = GetGameBinaryExportErrors();
      if ( Errors.Count > 0 )
      {
        return null;
      }
      // Every exported map in ONE file (the per-map export writes one file per
      // map instead, see ExportAsGameBinaryFiles - kept for a later "which
      // maps go into which file" grouping). Maps flagged "not exported" are
      // skipped WHOLESALE: they occupy no slot in any per-map array, so the
      // exported map indices are positions in this filtered list, not in the
      // editor's map list.
      return BuildGameBinary( ExportedMaps(), StartMapExportIndex(), ExportedCharsets(), GetMapStringsForExport(),
                              ExportMarkers, ExportColors, ExportPassable, Errors );
    }



    /// <summary>
    /// The map the game begins on, among the exported maps: Maps[StartMapIndex],
    /// or the first exported map when the start map is itself excluded (or
    /// out of range). Null when no map is exported.
    /// </summary>
    public Map StartMapForExport()
    {
      var exported = ExportedMaps();
      if ( ( StartMapIndex >= 0 )
      &&   ( StartMapIndex < Maps.Count )
      &&   ( exported.Contains( Maps[StartMapIndex] ) ) )
      {
        return Maps[StartMapIndex];
      }
      return ( exported.Count > 0 ) ? exported[0] : null;
    }



    /// <summary>
    /// The start map's position among the exported maps - the start byte of
    /// the single-file game binary (ExportAsGameBinary), which counts maps by
    /// position. StartMapIndex refers to the editor's map list; a start map
    /// that is itself excluded (or out of range) falls back to 0, the first
    /// exported map. The per-map export names the start map by its MapID
    /// instead (MAP_START_ID, see StartMapForExport).
    /// </summary>
    public int StartMapExportIndex()
    {
      var start = StartMapForExport();
      return ( start == null ) ? 0 : ExportedMaps().IndexOf( start );
    }



    /// <summary>
    /// The lowest map ID from 1 to 255 no map holds, or -1 when all of them
    /// are taken. Exclude (the map being renumbered) does not count as
    /// taken, so a map already holding the lowest free ID keeps it. 0 is a
    /// valid ID (a migrated project's first exported map has it) but is
    /// never handed out - the same start-at-1 rule as the editor's other
    /// free-ID searches.
    /// </summary>
    public int FindFreeMapID( Map Exclude )
    {
      var inUse = new HashSet<int>();
      foreach ( var map in Maps )
      {
        if ( map == Exclude )
        {
          continue;
        }
        inUse.Add( map.MapID );
      }
      for ( int id = 1; id <= 255; ++id )
      {
        if ( !inUse.Contains( id ) )
        {
          return id;
        }
      }
      return -1;
    }



    /// <summary>
    /// Gives every map without an ID (MapID -1) one. When NO map has an ID
    /// the project was saved before map IDs existed: its exported maps get
    /// their exported position as ID - the number their files and door
    /// markers already use - and the maps flagged "not exported" the lowest
    /// free IDs from 1 after them. Otherwise only the maps lacking an ID get
    /// the lowest free one from 1. IDs a map already has, duplicates
    /// included, are never changed: they are the user's.
    /// </summary>
    public void AssignMissingMapIDs()
    {
      if ( Maps.TrueForAll( map => map.MapID < 0 ) )
      {
        var exported = ExportedMaps();
        for ( int i = 0; ( i < exported.Count ) && ( i <= 255 ); ++i )
        {
          exported[i].MapID = i;
        }
      }
      foreach ( var map in Maps )
      {
        if ( map.MapID < 0 )
        {
          map.MapID = FindFreeMapID( map );
        }
      }
    }



    /// <summary>
    /// The game binary of exportMaps in one file: the 65-byte header, one tile
    /// section per charset of exportCharsets (compacted order = directory
    /// order), the per-map tables, and emittableStrings with their authored
    /// String IDs. Null on a hard error (added to Errors).
    /// </summary>
    private GR.Memory.ByteBuffer BuildGameBinary( List<Map> exportMaps, int startMapExportIndex, List<MapCharset> exportCharsets,
                                                  List<MapString> emittableStrings,
                                                  bool ExportMarkers, bool ExportColors, bool ExportPassable, List<string> Errors,
                                                  GameBinaryLayout Capture = null )
    {
      // Capture (optional) is filled at the very points the values are
      // written - the custom text exports read the exported data from it.
      // It never changes a byte of the binary.
      var buf = new GR.Memory.ByteBuffer();

      // The archetype property schema has to be exportable before a byte is
      // written (ExportAsGameBinaryFiles checks it once up front; this covers
      // the direct callers).
      var propertyErrors = GetEntityPropertyErrors();
      if ( propertyErrors.Count > 0 )
      {
        Errors.AddRange( propertyErrors );
        return null;
      }
      // Every entity type placed on a map of this file gets one archetype
      // property record at the end; each entity record's bytes 9/10 are
      // patched with its type's record offset once the records are written.
      var usedEntityTypes       = new HashSet<EntityType>();
      var entityPropertyPatches = new List<EntityPropertyPatch>();

      // Every pointer written below is a FILE-RELATIVE OFFSET — the distance in
      // bytes from the start of this binary (the header begins at offset 0). The
      // runtime is responsible for adding wherever it loaded the file to, so the
      // data can be relocated freely. (There used to be an absolute BaseAddress
      // parameter that baked a load address into every pointer; it was removed.)

      // ========== HEADER (65 bytes, 0x41) ==========
      buf.AppendU8( 11 );   // +$00 marker_stride (bytes per marker record: tag, x, y, value1, value2, flags, group_id, link_to_id, link_id, value3, value4) — flags is a bitfield: bit0 = Enabled, bit1 = Triggered, bit2 = AutoDisableGroupAfterTrigger; value3/value4 are appended last (offsets $09, $0A)
      buf.AppendU8( 0 );    // +$01 tile_count of COMPACTED charset 0 (patched below)
      buf.AppendU8( (byte)exportMaps.Count );   // +$02
      // Starting-map index — points runtime code at the map the level
      // begins on. Inserted here (not appended at the end) so it sits
      // alongside the other map metadata; every offset below shifts by 1.
      // Remapped to the EXPORTED ordinal (see above).
      buf.AppendU8( (byte)startMapExportIndex ); // +$03
      // 21 x 2-byte offset placeholders (+$04 .. +$2D)
      for ( int i = 0; i < 21; ++i )
        buf.AppendU16( 0 );
      buf.AppendU8( GAME_BINARY_ENTITY_STRIDE );    // +$2E entity_stride (bytes per entity record: index, tag, x, y, tile, value1, value2, enabled, triggered, props_lo, props_hi)
      // 3 x 2-byte entity offset placeholders (+$2F .. +$34)
      for ( int i = 0; i < 3; ++i )
        buf.AppendU16( 0 );
      // Map-strings section (v24+): a single byte count followed by three
      // 2-byte pointers to the MAP_STRING_LO, MAP_STRING_HI and
      // MAP_STRING_ID tables. Always emitted — even when the project has
      // no strings — so the header layout is fixed at 60 bytes regardless
      // of project content.
      buf.AppendU8( 0 );        // +$35 map_string_count (patched below)
      buf.AppendU16( 0 );       // +$36 offset_map_string_lo (patched below)
      buf.AppendU16( 0 );       // +$38 offset_map_string_hi (patched below)
      buf.AppendU16( 0 );       // +$3A offset_map_string_id (patched below)
      // Multiple character sets (v29). APPENDED so every earlier offset stays
      // put: a per-map table of compacted charset indices, the number of
      // exported charsets, and the charset directory (one 15-byte record per
      // exported charset with its tile count and its seven tile-table
      // pointers). The legacy tile fields above keep describing compacted
      // charset 0, so single-charset code keeps working.
      buf.AppendU16( 0 );       // +$3C offset_map_charset_index (patched below)
      buf.AppendU8( 0 );        // +$3E charset_count (patched below)
      buf.AppendU16( 0 );       // +$3F offset_charset_directory (patched below)

      // Header offset positions (byte offset within header for each pointer)
      const int HDR_TILES_WIDTH       = 0x04;
      const int HDR_TILES_HEIGHT      = 0x06;
      const int HDR_TILES_FLAGS       = 0x08;
      const int HDR_TILE_CHAR_OFF_LO  = 0x0A;
      const int HDR_TILE_CHAR_OFF_HI  = 0x0C;
      const int HDR_TILE_COLOR_OFF_LO = 0x0E;
      const int HDR_TILE_COLOR_OFF_HI = 0x10;
      const int HDR_MAP_WIDTH         = 0x12;
      const int HDR_MAP_HEIGHT        = 0x14;
      const int HDR_MAP_BG_COLOR      = 0x16;
      const int HDR_MAP_MC1_COLOR     = 0x18;
      const int HDR_MAP_MC2_COLOR     = 0x1A;
      const int HDR_MAP_MARKER_COUNT  = 0x1C;
      const int HDR_MAP_CHAR_GRID_LO  = 0x1E;
      const int HDR_MAP_CHAR_GRID_HI  = 0x20;
      const int HDR_MAP_COLOR_GRID_LO = 0x22;
      const int HDR_MAP_COLOR_GRID_HI = 0x24;
      const int HDR_MAP_PASSABLE_LO   = 0x26;
      const int HDR_MAP_PASSABLE_HI   = 0x28;
      const int HDR_MAP_MARKERS_LO    = 0x2A;
      const int HDR_MAP_MARKERS_HI    = 0x2C;
      const int HDR_MAP_ENTITY_COUNT  = 0x2F;
      const int HDR_MAP_ENTITIES_LO   = 0x31;
      const int HDR_MAP_ENTITIES_HI   = 0x33;
      const int HDR_MAP_STRING_COUNT  = 0x35;
      const int HDR_MAP_STRING_LO     = 0x36;
      const int HDR_MAP_STRING_HI     = 0x38;
      const int HDR_MAP_STRING_ID     = 0x3A;
      const int HDR_TILE_COUNT        = 0x01;
      const int HDR_MAP_CHARSET_INDEX = 0x3C;
      const int HDR_CHARSET_COUNT     = 0x3E;
      const int HDR_CHARSET_DIRECTORY = 0x3F;
      const int CHARSET_RECORD_SIZE   = 15;

      // ========== TILE SECTIONS — one per exported charset, compacted order ==========
      var sections = new List<TileSectionPointers>( exportCharsets.Count );
      foreach ( var cs in exportCharsets )
      {
        sections.Add( WriteTileSection( buf, cs.Tiles ) );
      }
      // The legacy header fields describe compacted charset 0 (= directory
      // entry 0) so single-charset consumers keep working without reading
      // the directory. Nothing exported: they stay 0 = "section absent".
      if ( sections.Count > 0 )
      {
        buf.SetU8At( HDR_TILE_COUNT, (byte)sections[0].TileCount );
        buf.SetU16At( HDR_TILES_WIDTH, sections[0].TilesWidth );
        buf.SetU16At( HDR_TILES_HEIGHT, sections[0].TilesHeight );
        buf.SetU16At( HDR_TILES_FLAGS, sections[0].TilesFlags );
        buf.SetU16At( HDR_TILE_CHAR_OFF_LO, sections[0].TileCharOffLo );
        buf.SetU16At( HDR_TILE_CHAR_OFF_HI, sections[0].TileCharOffHi );
        buf.SetU16At( HDR_TILE_COLOR_OFF_LO, sections[0].TileColorOffLo );
        buf.SetU16At( HDR_TILE_COLOR_OFF_HI, sections[0].TileColorOffHi );
      }

      // ========== CHARSET DIRECTORY ==========
      // Every value is already known — no patch pass.
      buf.SetU8At( HDR_CHARSET_COUNT, (byte)sections.Count );
      buf.SetU16At( HDR_CHARSET_DIRECTORY, (ushort)( buf.Length ) );
      foreach ( var section in sections )
      {
        buf.AppendU8( (byte)section.TileCount );
        buf.AppendU16( section.TilesWidth );
        buf.AppendU16( section.TilesHeight );
        buf.AppendU16( section.TilesFlags );
        buf.AppendU16( section.TileCharOffLo );
        buf.AppendU16( section.TileCharOffHi );
        buf.AppendU16( section.TileColorOffLo );
        buf.AppendU16( section.TileColorOffHi );
      }
      System.Diagnostics.Debug.Assert( CHARSET_RECORD_SIZE == 15 );
      if ( Capture != null )
      {
        Capture.TileCount              = ( sections.Count > 0 ) ? sections[0].TileCount : 0;
        Capture.CharsetDirectoryOffset = buf.UInt16At( HDR_CHARSET_DIRECTORY );
      }

      // ========== MAP METADATA ARRAYS ==========

      // Flatten editor tile layers into per-map tile + colour grids. Every tile
      // read below uses the flattened grid, so upper layers export (topmost tile
      // wins). Single-layer maps flatten to the Background unchanged (exports
      // stay byte-identical). Passability is whole-map and read directly.
      var flatTilesPerMap = new GR.Game.Layer<int>[exportMaps.Count];
      var flatColorPerMap = new GR.Game.Layer<int>[exportMaps.Count];
      for ( int fm = 0; fm < exportMaps.Count; ++fm )
      {
        GR.Game.Layer<int> ftiles, fcolor;
        FlattenLayers( exportMaps[fm], out ftiles, out fcolor );
        flatTilesPerMap[fm] = ftiles;
        flatColorPerMap[fm] = fcolor;
      }

      // Pre-compute char-level dimensions and marker counts for all maps
      int[] exportWidths = new int[exportMaps.Count];
      int[] exportHeights = new int[exportMaps.Count];
      int[] markerCounts = new int[exportMaps.Count];
      int[] entityCounts = new int[exportMaps.Count];
      for ( int m = 0; m < exportMaps.Count; ++m )
      {
        var map = exportMaps[m];
        var mapCharset = CharsetOf( map );
        var tiles = mapCharset.Tiles;
        int ew = map.Tiles.Width * map.TileSpacingX;
        int eh = map.Tiles.Height * map.TileSpacingY;
        for ( int ty = 0; ty < map.Tiles.Height; ++ty )
        {
          for ( int tx = 0; tx < map.Tiles.Width; ++tx )
          {
            int tileIndex = GetExportTileIndex( mapCharset, flatTilesPerMap[m][tx, ty] );
            if ( ( tileIndex >= 0 ) && ( tileIndex < tiles.Count ) )
            {
              var tile = tiles[tileIndex];
              int w = tx * map.TileSpacingX + tile.Chars.Width;
              int h = ty * map.TileSpacingY + tile.Chars.Height;
              if ( w > ew ) ew = w;
              if ( h > eh ) eh = h;
            }
          }
        }
        exportWidths[m] = ew;
        exportHeights[m] = eh;
        markerCounts[m] = ExportMarkers ? ExpandMarkers( map ).Count : 0;
        entityCounts[m] = map.Entities.Count;
      }

      // map_width[]
      buf.SetU16At( HDR_MAP_WIDTH, (ushort)( buf.Length ) );
      for ( int m = 0; m < exportMaps.Count; ++m )
        buf.AppendU8( (byte)exportWidths[m] );

      // map_height[]
      buf.SetU16At( HDR_MAP_HEIGHT, (ushort)( buf.Length ) );
      for ( int m = 0; m < exportMaps.Count; ++m )
        buf.AppendU8( (byte)exportHeights[m] );

      // map_bg_color[]
      buf.SetU16At( HDR_MAP_BG_COLOR, (ushort)( buf.Length ) );
      for ( int m = 0; m < exportMaps.Count; ++m )
        buf.AppendU8( (byte)( exportMaps[m].AlternativeBackgroundColor >= 0 ? exportMaps[m].AlternativeBackgroundColor : BackgroundColor ) );

      // map_mc1_color[]
      buf.SetU16At( HDR_MAP_MC1_COLOR, (ushort)( buf.Length ) );
      for ( int m = 0; m < exportMaps.Count; ++m )
        buf.AppendU8( (byte)( exportMaps[m].AlternativeMultiColor1 >= 0 ? exportMaps[m].AlternativeMultiColor1 : MultiColor1 ) );

      // map_mc2_color[]
      buf.SetU16At( HDR_MAP_MC2_COLOR, (ushort)( buf.Length ) );
      for ( int m = 0; m < exportMaps.Count; ++m )
        buf.AppendU8( (byte)( exportMaps[m].AlternativeMultiColor2 >= 0 ? exportMaps[m].AlternativeMultiColor2 : MultiColor2 ) );

      // map_marker_count[]
      buf.SetU16At( HDR_MAP_MARKER_COUNT, (ushort)( buf.Length ) );
      for ( int m = 0; m < exportMaps.Count; ++m )
        buf.AppendU8( (byte)markerCounts[m] );

      // map_entity_count[]
      buf.SetU16At( HDR_MAP_ENTITY_COUNT, (ushort)( buf.Length ) );
      for ( int m = 0; m < exportMaps.Count; ++m )
        buf.AppendU8( (byte)entityCounts[m] );

      // map_charset_index[] — the COMPACTED index of each exported map's
      // charset. A map whose charset is not exported gets 0;
      // GetCharsetExportWarnings() told the user before we got here (warn,
      // never block).
      buf.SetU16At( HDR_MAP_CHARSET_INDEX, (ushort)( buf.Length ) );
      for ( int m = 0; m < exportMaps.Count; ++m )
      {
        int ci = exportCharsets.IndexOf( CharsetOf( exportMaps[m] ) );
        buf.AppendU8( (byte)( ( ci < 0 ) ? 0 : ci ) );
      }

      // ========== MAP DATA LOOKUP TABLES (placeholders) ==========

      int mapCharGridLoPos = (int)buf.Length;
      buf.SetU16At( HDR_MAP_CHAR_GRID_LO, (ushort)( buf.Length ) );
      for ( int m = 0; m < exportMaps.Count; ++m ) buf.AppendU8( 0 );
      int mapCharGridHiPos = (int)buf.Length;
      buf.SetU16At( HDR_MAP_CHAR_GRID_HI, (ushort)( buf.Length ) );
      for ( int m = 0; m < exportMaps.Count; ++m ) buf.AppendU8( 0 );

      int mapColorGridLoPos = (int)buf.Length;
      buf.SetU16At( HDR_MAP_COLOR_GRID_LO, (ushort)( buf.Length ) );
      for ( int m = 0; m < exportMaps.Count; ++m ) buf.AppendU8( 0 );
      int mapColorGridHiPos = (int)buf.Length;
      buf.SetU16At( HDR_MAP_COLOR_GRID_HI, (ushort)( buf.Length ) );
      for ( int m = 0; m < exportMaps.Count; ++m ) buf.AppendU8( 0 );

      int mapPassableLoPos = (int)buf.Length;
      buf.SetU16At( HDR_MAP_PASSABLE_LO, (ushort)( buf.Length ) );
      for ( int m = 0; m < exportMaps.Count; ++m ) buf.AppendU8( 0 );
      int mapPassableHiPos = (int)buf.Length;
      buf.SetU16At( HDR_MAP_PASSABLE_HI, (ushort)( buf.Length ) );
      for ( int m = 0; m < exportMaps.Count; ++m ) buf.AppendU8( 0 );

      int mapMarkersLoPos = (int)buf.Length;
      buf.SetU16At( HDR_MAP_MARKERS_LO, (ushort)( buf.Length ) );
      for ( int m = 0; m < exportMaps.Count; ++m ) buf.AppendU8( 0 );
      int mapMarkersHiPos = (int)buf.Length;
      buf.SetU16At( HDR_MAP_MARKERS_HI, (ushort)( buf.Length ) );
      for ( int m = 0; m < exportMaps.Count; ++m ) buf.AppendU8( 0 );

      int mapEntitiesLoPos = (int)buf.Length;
      buf.SetU16At( HDR_MAP_ENTITIES_LO, (ushort)( buf.Length ) );
      for ( int m = 0; m < exportMaps.Count; ++m ) buf.AppendU8( 0 );
      int mapEntitiesHiPos = (int)buf.Length;
      buf.SetU16At( HDR_MAP_ENTITIES_HI, (ushort)( buf.Length ) );
      for ( int m = 0; m < exportMaps.Count; ++m ) buf.AppendU8( 0 );

      // ========== PER-MAP VARIABLE DATA ==========

      for ( int m = 0; m < exportMaps.Count; ++m )
      {
        var map = exportMaps[m];
        var mapCharset = CharsetOf( map );
        var tiles = mapCharset.Tiles;
        int ew = exportWidths[m];
        int eh = exportHeights[m];

        GameBinaryMapLayout mapLayout = null;
        if ( Capture != null )
        {
          // The colours and the charset index are read back from the tables
          // written above, so the capture holds the bytes, not a formula.
          mapLayout = new GameBinaryMapLayout()
          {
            Map             = map,
            ExportIndex     = m,
            Width           = ew,
            Height          = eh,
            BackgroundColor = buf.ByteAt( buf.UInt16At( HDR_MAP_BG_COLOR ) + m ),
            MultiColor1     = buf.ByteAt( buf.UInt16At( HDR_MAP_MC1_COLOR ) + m ),
            MultiColor2     = buf.ByteAt( buf.UInt16At( HDR_MAP_MC2_COLOR ) + m ),
            CharsetIndex    = buf.ByteAt( buf.UInt16At( HDR_MAP_CHARSET_INDEX ) + m )
          };
          Capture.Maps.Add( mapLayout );
        }

        // Build char grid and color grid
        var charGrid = new byte[ew * eh];
        var colorGrid = new byte[ew * eh];
        for ( int ty = 0; ty < map.Tiles.Height; ++ty )
        {
          for ( int tx = 0; tx < map.Tiles.Width; ++tx )
          {
            int tileIndex = GetExportTileIndex( mapCharset, flatTilesPerMap[m][tx, ty] );
            if ( ( tileIndex >= 0 )
            &&   ( tileIndex < tiles.Count )
            &&   ( tileIndex != Settings.Assembly.EmptyTileIndex || !Settings.Assembly.EmptyTileCompressionEnabled ) )
            {
              var tile = tiles[tileIndex];
              // Per-CHARACTER color override: each char of the tile
              // placement has its own slot in TileColorOverrides indexed
              // by character coords. -1 means "use the tile's intrinsic
              // colour for this character"; 0..15 means "paint this
              // single character in that C64 colour".
              for ( int cy = 0; cy < tile.Chars.Height; ++cy )
              {
                for ( int cx = 0; cx < tile.Chars.Width; ++cx )
                {
                  int finalX = tx * map.TileSpacingX + cx;
                  int finalY = ty * map.TileSpacingY + cy;
                  if ( ( finalX < ew ) && ( finalY < eh ) )
                  {
                    int charOverride = -1;
                    var flatColor = flatColorPerMap[m];
                    if ( ( finalX < flatColor.Width )
                    &&   ( finalY < flatColor.Height ) )
                    {
                      charOverride = flatColor[finalX, finalY];
                    }
                    int off = finalX + finalY * ew;
                    charGrid[off] = tile.Chars[cx, cy].Character;
                    colorGrid[off] = ( charOverride >= 0 )
                                     ? (byte)charOverride
                                     : tile.Chars[cx, cy].Color;
                  }
                }
              }
            }
          }
        }

        // Write char grid, patch lookup table
        int charGridAddr = (int)buf.Length;
        if ( mapLayout != null )
        {
          mapLayout.CharGridOffset = charGridAddr;
        }
        buf.SetU8At( mapCharGridLoPos + m, (byte)( charGridAddr & 0xFF ) );
        buf.SetU8At( mapCharGridHiPos + m, (byte)( ( charGridAddr >> 8 ) & 0xFF ) );
        for ( int i = 0; i < charGrid.Length; ++i )
          buf.AppendU8( charGrid[i] );

        // Write color grid
        if ( ExportColors )
        {
          int colorGridAddr = (int)buf.Length;
          if ( mapLayout != null )
          {
            mapLayout.ColorGridOffset = colorGridAddr;
          }
          buf.SetU8At( mapColorGridLoPos + m, (byte)( colorGridAddr & 0xFF ) );
          buf.SetU8At( mapColorGridHiPos + m, (byte)( ( colorGridAddr >> 8 ) & 0xFF ) );
          for ( int i = 0; i < colorGrid.Length; ++i )
            buf.AppendU8( colorGrid[i] );
        }

        // Write passable bits
        if ( ExportPassable )
        {
          int passableAddr = (int)buf.Length;
          if ( mapLayout != null )
          {
            mapLayout.PassableOffset = passableAddr;
          }
          buf.SetU8At( mapPassableLoPos + m, (byte)( passableAddr & 0xFF ) );
          buf.SetU8At( mapPassableHiPos + m, (byte)( ( passableAddr >> 8 ) & 0xFF ) );

          bool[] passable = new bool[ew * eh];
          for ( int idx = 0; idx < passable.Length; ++idx )
            passable[idx] = true;
          for ( int ty = 0; ty < map.Tiles.Height; ++ty )
          {
            for ( int tx = 0; tx < map.Tiles.Width; ++tx )
            {
              int tileIndex = GetExportTileIndex( mapCharset, flatTilesPerMap[m][tx, ty] );
              if ( ( tileIndex >= 0 ) && ( tileIndex < tiles.Count ) && ( !tiles[tileIndex].Passable ) )
              {
                var tile = tiles[tileIndex];
                for ( int cy = 0; cy < tile.Chars.Height; ++cy )
                {
                  for ( int cx = 0; cx < tile.Chars.Width; ++cx )
                  {
                    int px = tx * map.TileSpacingX + cx;
                    int py = ty * map.TileSpacingY + cy;
                    if ( ( px < ew ) && ( py < eh ) )
                      passable[py * ew + px] = false;
                  }
                }
              }
            }
          }
          // Per-character one-way "blocked" override pass — see the
          // matching block in ExportAsAssembly for full rationale. true
          // forces impassable; false defers to the tile-driven decision
          // above. Cannot turn an impassable char passable.
          if ( ( map.CharBlockedOverrides.Width  > 0 )
          &&   ( map.CharBlockedOverrides.Height > 0 ) )
          {
            int ovW = System.Math.Min( map.CharBlockedOverrides.Width,  ew );
            int ovH = System.Math.Min( map.CharBlockedOverrides.Height, eh );
            for ( int cy = 0; cy < ovH; ++cy )
            {
              for ( int cx = 0; cx < ovW; ++cx )
              {
                if ( map.CharBlockedOverrides[cx, cy] )
                {
                  passable[cy * ew + cx] = false;
                }
              }
            }
          }
          for ( int y = 0; y < eh; ++y )
          {
            int currentX = 0;
            while ( currentX < ew )
            {
              byte bits = 0;
              for ( int bitIndex = 0; bitIndex < 8; ++bitIndex )
              {
                if ( ( currentX + bitIndex < ew ) && ( passable[y * ew + currentX + bitIndex] ) )
                  bits |= (byte)( 1 << ( 7 - bitIndex ) );
              }
              buf.AppendU8( bits );
              currentX += 8;
            }
          }
        }

        // Write markers — sorted by TagID (ascending), so lower-numbered types
        // come first and higher-numbered types come last. This lets the engine
        // rely on grouping for early-out scans or bucket-by-tag dispatch.
        if ( ExportMarkers )
        {
          int markersAddr = (int)buf.Length;
          if ( mapLayout != null )
          {
            mapLayout.MarkersOffset = markersAddr;
          }
          buf.SetU8At( mapMarkersLoPos + m, (byte)( markersAddr & 0xFF ) );
          buf.SetU8At( mapMarkersHiPos + m, (byte)( ( markersAddr >> 8 ) & 0xFF ) );

          // Fan each marker out into one 1x1 record per cell of its
          // Width x Height footprint, then precompute (marker, tagId) pairs.
          var expandedMarkers = ExpandMarkers( map );
          var markerPairs = new List<KeyValuePair<Marker, byte>>( expandedMarkers.Count );
          foreach ( var marker in expandedMarkers )
          {
            byte tagId = 0;
            foreach ( var mt in MarkerTypes )
            {
              if ( mt.ID == marker.Type )
              {
                tagId = (byte)mt.TagID;
                break;
              }
            }
            markerPairs.Add( new KeyValuePair<Marker, byte>( marker, tagId ) );
          }
          markerPairs.Sort( ( a, b ) => a.Value.CompareTo( b.Value ) );

          foreach ( var pair in markerPairs )
          {
            var marker = pair.Key;
            byte tagId = pair.Value;
            buf.AppendU8( tagId );
            buf.AppendU8( (byte)marker.X );
            buf.AppendU8( (byte)marker.Y );
            buf.AppendU8( marker.Value1 );
            buf.AppendU8( marker.Value2 );
            // Packed flags byte: bit 0 = Enabled, bit 1 = Triggered,
            // bit 2 = AutoDisableGroupAfterTrigger (when this marker fires the
            // runtime disables every marker sharing its GroupId). Mask
            // constants are emitted into the asm sidecar as
            // MAP_MARKER_FLAGS_MASK_ENABLED / MAP_MARKER_FLAGS_MASK_TRIGGERED /
            // MAP_MARKER_FLAGS_MASK_AUTO_DISABLE_GROUP.
            byte flags = 0;
            if ( marker.Enabled )                 flags |= 0x01;
            if ( marker.Triggered )               flags |= 0x02;
            if ( marker.AutoDisableGroupAfterTrigger ) flags |= 0x04;
            buf.AppendU8( flags );
            buf.AppendU8( marker.GroupId );
            // Trigger-chain link fields.
            buf.AppendU8( marker.LinkToID );
            buf.AppendU8( marker.LinkID );
            // Value3/Value4 appended last (offsets $09, $0A) so the existing
            // record offsets (tag..link_id) stay put for backward compatibility.
            buf.AppendU8( marker.Value3 );
            buf.AppendU8( marker.Value4 );
            if ( mapLayout != null )
            {
              // The record just written: the expanded 1x1 marker, in sorted order.
              mapLayout.Markers.Add( new GameBinaryMarkerRecord()
              {
                Index  = mapLayout.Markers.Count,
                Offset = markersAddr + mapLayout.Markers.Count * 11,
                Tag    = tagId,
                Flags  = flags,
                Marker = marker
              } );
            }
          }
        }

        // Write entities — sorted by TagID (ascending), matching marker sort.
        if ( map.Entities.Count > 0 )
        {
          int entitiesAddr = (int)buf.Length;
          if ( mapLayout != null )
          {
            mapLayout.EntitiesOffset = entitiesAddr;
          }
          buf.SetU8At( mapEntitiesLoPos + m, (byte)( entitiesAddr & 0xFF ) );
          buf.SetU8At( mapEntitiesHiPos + m, (byte)( ( entitiesAddr >> 8 ) & 0xFF ) );

          // Precompute (entity, tagId, tileIndex) once so we can sort + emit
          // without re-doing the EntityType lookup per field.
          var entityTriples = new List<KeyValuePair<Entity, ushort>>( map.Entities.Count );
          var typeByEntity  = new Dictionary<Entity, EntityType>();
          foreach ( var entity in map.Entities )
          {
            byte tagId = 0;
            byte tileIdx = 0;
            foreach ( var et in EntityTypes )
            {
              if ( et.ID == entity.Type )
              {
                typeByEntity[entity] = et;
                usedEntityTypes.Add( et );
                tagId = (byte)et.TagID;
                // The type's tile in THIS map's charset, written raw: "none"
                // stays $FF as it always did (GetEntityTileExportWarnings
                // reports it before the export).
                tileIdx = (byte)mapCharset.EntityTileOf( et );
                break;
              }
            }
            // Pack (tagId, tileIdx) as ushort so one .Sort call does what we need.
            entityTriples.Add( new KeyValuePair<Entity, ushort>( entity, (ushort)( ( tagId << 8 ) | tileIdx ) ) );
          }
          entityTriples.Sort( ( a, b ) => ( a.Value >> 8 ).CompareTo( b.Value >> 8 ) );

          // Per-map, post-sort, zero-based entity index — emitted as the
          // FIRST byte of each record so the runtime can identify each entity
          // by its position in this map's entity table without re-counting.
          // This index is intentionally NOT stored in the editor model:
          // it's recomputed every export from the live (sorted) order.
          byte entityIndex = 0;
          foreach ( var pair in entityTriples )
          {
            var entity = pair.Key;
            byte tagId   = (byte)( pair.Value >> 8 );
            byte tileIdx = (byte)( pair.Value & 0xff );
            buf.AppendU8( entityIndex );
            buf.AppendU8( tagId );
            buf.AppendU8( (byte)entity.X );
            buf.AppendU8( (byte)entity.Y );
            buf.AppendU8( tileIdx );
            buf.AppendU8( entity.Value1 );
            buf.AppendU8( entity.Value2 );
            buf.AppendU8( (byte)( entity.Enabled ? 1 : 0 ) );
            buf.AppendU8( (byte)( entity.Triggered ? 1 : 0 ) );
            // Bytes 9/10: the file-relative offset of the type's archetype
            // property record, patched once the records are written.
            int propsPatchPos = (int)buf.Length;
            buf.AppendU16( 0 );
            EntityType recordType;
            typeByEntity.TryGetValue( entity, out recordType );
            GameBinaryEntityRecord layoutRecord = null;
            if ( mapLayout != null )
            {
              layoutRecord = new GameBinaryEntityRecord()
              {
                Index  = entityIndex,
                Offset = entitiesAddr + entityIndex * GAME_BINARY_ENTITY_STRIDE,
                Tag    = tagId,
                Tile   = tileIdx,
                Entity = entity
              };
              mapLayout.Entities.Add( layoutRecord );
            }
            entityPropertyPatches.Add( new EntityPropertyPatch() { Position = propsPatchPos, Type = recordType, Record = layoutRecord } );
            ++entityIndex;
          }
        }
      }

      // ========== MAP STRINGS (v24+) ==========
      //
      // Layout, written sequentially after all per-map data:
      //   1. MAP_STRING_LO table — N bytes, low byte of each string's address
      //   2. MAP_STRING_HI table — N bytes, high byte of each string's address
      //   3. The N concatenated byte streams (one per emitted string)
      //
      // The header pointers at +$35 / +$37 hold the file-relative offsets of
      // the LO and HI tables; +$34 holds N. When the project has no
      // emittable strings the count is 0 and the LO/HI pointers stay
      // zero (the per-map empty-data convention).
      // Binary tables cover GetMapStringsForExport() in source order —
      // UNUSED strings (no SHOW_MAP_MESSAGE marker references their
      // StringID in any map) are omitted, which is safe because the
      // runtime resolves strings via the MAP_STRING_ID table, not by raw
      // position. Labels are editor metadata, not part of the binary; the
      // .asm sidecar walks the SAME export list so its .const indices
      // always line up with the tables here.
      if ( emittableStrings.Count > 0 )
      {
        // Pre-build every byte stream so we know each one's exact length
        // before we start patching pointers.
        var streams = new List<GR.Memory.ByteBuffer>( emittableStrings.Count );
        foreach ( var ms in emittableStrings )
        {
          streams.Add( BuildMapStringByteStream(
            ms,
            MapStringsLowercaseIndex,
            MapStringsUppercaseIndex,
            MapStringsNumbersIndex,
            MapStringsTextAreaWidth ) );
        }

        // LO / HI tables get placeholder bytes; we patch them once we know
        // each stream's final address.
        int loTablePos = (int)buf.Length;
        buf.SetU16At( HDR_MAP_STRING_LO, (ushort)( loTablePos ) );
        for ( int i = 0; i < emittableStrings.Count; ++i ) buf.AppendU8( 0 );

        int hiTablePos = (int)buf.Length;
        buf.SetU16At( HDR_MAP_STRING_HI, (ushort)( hiTablePos ) );
        for ( int i = 0; i < emittableStrings.Count; ++i ) buf.AppendU8( 0 );

        // String-ID table — one byte per string, written right after the
        // LO/HI pointer tables. Each value is the authored MapString.StringID
        // (0..255, default 0). Runtime scans this table to map a StringID
        // back to its index, then uses MAP_STRING_LO/HI[index] for the
        // address. Values are known up front, so no placeholder/patch step.
        buf.SetU16At( HDR_MAP_STRING_ID, (ushort)( (int)buf.Length ) );
        for ( int i = 0; i < emittableStrings.Count; ++i )
          buf.AppendU8( emittableStrings[i].StringID );

        // Now write the byte streams and patch the LO/HI pointer tables.
        for ( int i = 0; i < emittableStrings.Count; ++i )
        {
          int streamAddr = (int)buf.Length;
          buf.SetU8At( loTablePos + i, (byte)( streamAddr & 0xFF ) );
          buf.SetU8At( hiTablePos + i, (byte)( ( streamAddr >> 8 ) & 0xFF ) );
          buf.Append( streams[i] );
          if ( Capture != null )
          {
            Capture.Strings.Add( new GameBinaryStringRecord()
            {
              Index  = i,
              Offset = streamAddr,
              Size   = (int)streams[i].Length,
              String = emittableStrings[i]
            } );
          }
        }

        // Stash the count last — clamp at 255 because the field is one byte.
        // (The asm sidecar's index constants will exceed that limit too if
        // there are more than 256 strings; that's an editor-side concern.)
        int count = emittableStrings.Count;
        if ( count > 255 ) count = 255;
        buf.SetU8At( HDR_MAP_STRING_COUNT, (byte)count );
      }

      // ========== ENTITY ARCHETYPE PROPERTY RECORDS ==========
      //
      // After everything else: one record per entity type placed on a map of
      // this file, in TagID (then ID) order, laid out by EntityPropertyLayout
      // (the numeric properties, then the BOOLs as bits). Every entity
      // record's bytes 9/10 (MAP_ENTITY_PROPS_LO/HI) get the file-relative
      // offset of its type's record; an entity of an unknown type keeps 0.
      // Without properties the records are empty and every pointer is the
      // end of the file. ENTITY_PROP_* in the entity labels sidecar are the
      // offsets (and masks) inside a record.
      int propertyRecordSize;
      EntityPropertyLayout( out propertyRecordSize );
      var recordTypes = new List<EntityType>( usedEntityTypes );
      recordTypes.Sort( ( a, b ) => ( a.TagID != b.TagID ) ? a.TagID.CompareTo( b.TagID ) : a.ID.CompareTo( b.ID ) );
      var recordOffsets = new Dictionary<EntityType, int>();
      if ( Capture != null )
      {
        Capture.EntityPropertiesOffset   = (int)buf.Length;
        Capture.EntityPropertyRecordSize = propertyRecordSize;
      }
      foreach ( var type in recordTypes )
      {
        int recordOffset = (int)buf.Length;
        recordOffsets[type] = recordOffset;
        buf.Append( BuildEntityPropertyRecord( type ) );
        if ( Capture != null )
        {
          Capture.EntityPropertyRecords.Add( new GameBinaryEntityPropertyRecord() { Type = type, Offset = recordOffset } );
        }
      }
      foreach ( var patch in entityPropertyPatches )
      {
        int recordOffset = 0;
        if ( ( patch.Type != null )
        &&   ( recordOffsets.ContainsKey( patch.Type ) ) )
        {
          recordOffset = recordOffsets[patch.Type];
        }
        buf.SetU16At( patch.Position, (ushort)recordOffset );
        if ( patch.Record != null )
        {
          patch.Record.PropertiesOffset = recordOffset;
        }
      }

      // Every pointer in the file is 16-bit; a bigger binary would have wrapped
      // silently. (The form's optional 2-byte load address is added afterwards
      // and is not part of the file-relative offsets.)
      if ( buf.Length > 0xFFFF )
      {
        Errors.Add( "the game binary is " + buf.Length + " bytes; every pointer in it is 16-bit, so it cannot exceed 65535 bytes" );
        return null;
      }
      if ( Capture != null )
      {
        Capture.Length = (int)buf.Length;
      }
      return buf;
    }



    /// <summary>An entity record's pointer bytes to patch with its type's archetype property record offset.</summary>
    private class EntityPropertyPatch
    {
      public int                    Position = 0;
      public EntityType             Type = null;
      public GameBinaryEntityRecord Record = null;
    };



    /// <summary>
    /// The game binary of ONE map: the same 65-byte layout with a map count of
    /// 1. The start map byte is 0 (the only map in the file - the project's
    /// start map is MAP_START_ID in the map labels sidecar), the map's own
    /// charset is the file's only tile section (directory entry 0,
    /// map_charset_index[0] = 0), and only the strings its own markers show
    /// are included, with their authored String IDs. Null on a hard error
    /// (Errors lists it).
    /// </summary>
    public GR.Memory.ByteBuffer ExportMapAsGameBinary( Map Map, bool ExportMarkers, bool ExportColors, bool ExportPassable, out List<string> Errors,
                                                       GameBinaryLayout Capture = null )
    {
      Errors = new List<string>();
      var charset = CharsetOf( Map );
      if ( charset.Tiles.Count > 255 )
      {
        Errors.Add( "map '" + Map.Name + "' uses character set '" + CharsetDisplayNameOf( charset ) + "' with " + charset.Tiles.Count
                  + " tiles; tile counts are one byte (max 255)" );
        return null;
      }
      var mapErrors = new List<string>();
      var buffer = BuildGameBinary( new List<Map>() { Map }, 0, new List<MapCharset>() { charset }, GetMapStringsForExport( Map ),
                                    ExportMarkers, ExportColors, ExportPassable, mapErrors, Capture );
      foreach ( var error in mapErrors )
      {
        Errors.Add( "map '" + Map.Name + "': " + error );
      }
      return buffer;
    }



    /// <summary>One exported map's files in the per-map game-binary export.</summary>
    public class GameBinaryMapFile
    {
      /// <summary>The map's ID: the number in all its file names and its MAP_ID_* constant.</summary>
      public int                  MapID = 0;
      public Map                  Map = null;
      /// <summary>File name of the map binary (no directory).</summary>
      public string               FileName = "";
      /// <summary>The map binary, see ExportMapAsGameBinary.</summary>
      public GR.Memory.ByteBuffer Data = null;
      /// <summary>File name of the map's charset file; "" when no charset file name pattern is set.</summary>
      public string               CharsetFileName = "";
      /// <summary>The map's charset characters (CharacterData); null without a charset file.</summary>
      public GR.Memory.ByteBuffer CharsetData = null;
      /// <summary>What was written into Data, record by record (one map, its own string table).</summary>
      public GameBinaryLayout     Layout = null;
    }



    /// <summary>
    /// The per-map game-binary export: one file per exported map, named by
    /// MapFilePattern with the map's ID (a plain %d gives four digits:
    /// MAP_0005.bin), plus - when a CharsetFilePattern is given - one charset
    /// file per map holding that map's charset, numbered the same way (a
    /// charset several maps share is written once for each of them). Every
    /// exported map needs an ID of its own. Null on a hard error; Errors
    /// lists every problem found.
    /// </summary>
    public List<GameBinaryMapFile> ExportAsGameBinaryFiles( string MapFilePattern, string CharsetFilePattern,
                                                            bool ExportMarkers, bool ExportColors, bool ExportPassable,
                                                            out List<string> Errors )
    {
      Errors = new List<string>();
      var exportMaps = ExportedMaps();
      // The archetype property schema is one per project: a bad export symbol
      // or an oversized record stops the export before any map, reported once.
      Errors.AddRange( GetEntityPropertyErrors() );
      // The files are named by map ID: two maps with one ID would write the
      // same files. Unique IDs of 0..255 also cap the map count at 256.
      var idOwners = new Dictionary<int, Map>();
      foreach ( var map in exportMaps )
      {
        if ( ( map.MapID < 0 )
        ||   ( map.MapID > 255 ) )
        {
          Errors.Add( "map '" + map.Name + "' has no map ID - set one on the Map tab" );
          continue;
        }
        Map owner;
        if ( idOwners.TryGetValue( map.MapID, out owner ) )
        {
          Errors.Add( "maps '" + owner.Name + "' and '" + map.Name + "' both have map ID " + map.MapID
                    + " - give one of them another ID on the Map tab" );
          continue;
        }
        idOwners[map.MapID] = map;
      }
      string error = ValidateFileNamePattern( MapFilePattern );
      if ( error != null )
      {
        Errors.Add( "map file name: " + error );
      }
      bool charsetFiles = !string.IsNullOrWhiteSpace( CharsetFilePattern );
      if ( charsetFiles )
      {
        error = ValidateFileNamePattern( CharsetFilePattern );
        if ( error != null )
        {
          Errors.Add( "charset file name: " + error );
        }
      }
      if ( Errors.Count > 0 )
      {
        return null;
      }

      var result = new List<GameBinaryMapFile>();
      var takenNames = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
      for ( int i = 0; i < exportMaps.Count; ++i )
      {
        var map = exportMaps[i];
        List<string> mapErrors;
        var layout = new GameBinaryLayout();
        var data = ExportMapAsGameBinary( map, ExportMarkers, ExportColors, ExportPassable, out mapErrors, layout );
        if ( data == null )
        {
          Errors.AddRange( mapErrors );
          continue;
        }
        var file = new GameBinaryMapFile() { MapID = map.MapID, Map = map, Data = data, Layout = layout };
        string name;
        TryFormatFileNamePattern( MapFilePattern, map.MapID, out name, out error );
        file.FileName = name;
        ClaimExportFileName( takenNames, name, "the file of map '" + map.Name + "'", Errors );
        if ( charsetFiles )
        {
          TryFormatFileNamePattern( CharsetFilePattern, map.MapID, out name, out error );
          file.CharsetFileName = name;
          file.CharsetData     = CharsetOf( map ).Charset.CharacterData();
          ClaimExportFileName( takenNames, name, "the charset file of map '" + map.Name + "'", Errors );
        }
        result.Add( file );
      }
      return ( Errors.Count > 0 ) ? null : result;
    }



    /// <summary>Adds Name to Taken under Owner, or an error when another owner already has it (one export writes each name once, whatever the folder).</summary>
    public static void ClaimExportFileName( Dictionary<string, string> Taken, string Name, string Owner, List<string> Errors )
    {
      string previous;
      if ( Taken.TryGetValue( Name, out previous ) )
      {
        Errors.Add( Owner + " and " + previous + " would both be written to '" + Name + "'" );
        return;
      }
      Taken[Name] = Owner;
    }



    /// <summary>Digits a plain %d gives in an export file name pattern: MAP_%d.bin gives MAP_0005.bin.</summary>
    public const int FILE_NAME_NUMBER_DIGITS = 4;



    /// <summary>
    /// Builds a file name from a pattern with a number placeholder: %d (the
    /// number as FILE_NAME_NUMBER_DIGITS digits, zero-padded), or an explicit
    /// width like %3d / %03d (zero-padded), used as given; %% is a literal
    /// percent sign. False (Error says why) without a placeholder, with any
    /// other % sequence, or when the result is not a valid file name.
    /// </summary>
    public static bool TryFormatFileNamePattern( string Pattern, int Number, out string FileName, out string Error )
    {
      FileName = "";
      Error    = null;
      if ( string.IsNullOrWhiteSpace( Pattern ) )
      {
        Error = "no file name given - type one with a %d placeholder for the map ID, e.g. MAP_%d.bin";
        return false;
      }
      var sb = new StringBuilder();
      int placeholders = 0;
      for ( int i = 0; i < Pattern.Length; ++i )
      {
        char c = Pattern[i];
        if ( c != '%' )
        {
          sb.Append( c );
          continue;
        }
        if ( ( i + 1 < Pattern.Length )
        &&   ( Pattern[i + 1] == '%' ) )
        {
          sb.Append( '%' );
          ++i;
          continue;
        }
        // %d, %Nd or %0Nd (N = one or two digits)
        int  j = i + 1;
        bool zeroPad = false;
        if ( ( j < Pattern.Length )
        &&   ( Pattern[j] == '0' ) )
        {
          zeroPad = true;
          ++j;
        }
        int width = 0;
        int widthDigits = 0;
        while ( ( j < Pattern.Length )
        &&      ( Pattern[j] >= '0' )
        &&      ( Pattern[j] <= '9' )
        &&      ( widthDigits < 2 ) )
        {
          width = width * 10 + ( Pattern[j] - '0' );
          ++widthDigits;
          ++j;
        }
        if ( ( j < Pattern.Length )
        &&   ( Pattern[j] == 'd' ) )
        {
          if ( widthDigits == 0 )
          {
            // A plain %d is the number as four digits (MAP_0005.bin).
            width   = FILE_NAME_NUMBER_DIGITS;
            zeroPad = true;
          }
          string digits = Number.ToString();
          if ( digits.Length < width )
          {
            digits = new string( zeroPad ? '0' : ' ', width - digits.Length ) + digits;
          }
          sb.Append( digits );
          ++placeholders;
          i = j;
          continue;
        }
        Error = "unknown placeholder '" + Pattern.Substring( i, Math.Min( j + 1, Pattern.Length ) - i )
              + "' - use %d (or %02d) for the map ID and %% for a percent sign";
        return false;
      }
      if ( placeholders == 0 )
      {
        Error = "'" + Pattern + "' has no %d placeholder - every map would get the same file name";
        return false;
      }
      FileName = sb.ToString();
      if ( FileName.IndexOfAny( System.IO.Path.GetInvalidFileNameChars() ) >= 0 )
      {
        Error    = "'" + FileName + "' is not a valid file name";
        FileName = "";
        return false;
      }
      return true;
    }



    /// <summary>Null when the pattern formats fine, else the reason (see TryFormatFileNamePattern).</summary>
    public static string ValidateFileNamePattern( string Pattern )
    {
      string fileName;
      string error;
      return TryFormatFileNamePattern( Pattern, 0, out fileName, out error ) ? null : error;
    }



    /// <summary>
    /// Generates a KickAssembler-style constants file that matches the exact byte
    /// layout used by <see cref="ExportAsGameBinary"/>. Intended to be saved next
    /// to the exported .bin so runtime code can include symbolic offsets instead
    /// of magic numbers. <paramref name="UserPrefix"/> is inserted verbatim at
    /// the very top of the file (e.g. for includes or namespace declarations).
    /// </summary>
    public static string GenerateGameBinaryHeaderAsm( string UserPrefix = null )
    {
      var sb = new StringBuilder();
      if ( !string.IsNullOrEmpty( UserPrefix ) )
      {
        sb.AppendLine( UserPrefix );
        if ( !UserPrefix.EndsWith( "\n" ) )
        {
          sb.AppendLine();
        }
      }
      sb.AppendLine( "// Auto-generated by C64Studio on game-binary export." );
      sb.AppendLine( "// Constants mirror the byte layout of the accompanying .bin file." );
      sb.AppendLine( "// Do not edit by hand — regenerated on every export." );
      sb.AppendLine( "//" );
      sb.AppendLine( "// All MAP_HEADER_* values are byte OFFSETS into the header, not stored" );
      sb.AppendLine( "// values. To read the stride at runtime: LDA MAP_HEADER + MAP_HEADER_MARKER_STRIDE" );
      sb.AppendLine( "// To step between marker records at compile time, use MAP_MARKER_SIZE." );
      sb.AppendLine( "//" );
      sb.AppendLine( "// IMPORTANT: every 16-bit pointer stored in this binary (the header" );
      sb.AppendLine( "// pointer tables AND the per-tile / per-map LO/HI lookup tables) is a" );
      sb.AppendLine( "// FILE-RELATIVE OFFSET — the byte distance from the start of the binary" );
      sb.AppendLine( "// (header byte 0), NOT an absolute address. The runtime must ADD the" );
      sb.AppendLine( "// address the file was loaded to before dereferencing any pointer, at" );
      sb.AppendLine( "// both indirection levels. This is what lets the map be relocated in" );
      sb.AppendLine( "// memory. A pointer of 0 means 'section absent' (the header occupies" );
      sb.AppendLine( "// offsets 0..$40, so no real section can start at offset 0)." );
      sb.AppendLine( "//" );
      sb.AppendLine( "// The export writes ONE FILE PER MAP. In each file the byte at" );
      sb.AppendLine( "// MAP_HEADER_MAPCOUNT holds 1 and the byte at MAP_HEADER_START_MAP_INDEX" );
      sb.AppendLine( "// holds 0, every per-map table has a single entry (index 0) and the" );
      sb.AppendLine( "// charset directory holds the map's own character set only. The" );
      sb.AppendLine( "// project's start map is MAP_START_ID in map_names.asm. The layout" );
      sb.AppendLine( "// itself still describes N maps per file." );
      sb.AppendLine();
      sb.AppendLine( "// ====== Game binary header (65 bytes) ======" );
      sb.AppendLine( "// One-byte fields at the start of the header (each constant is the field's offset):" );
      sb.AppendLine( ".const MAP_HEADER_MARKER_STRIDE                  = $00  // byte: marker record size" );
      sb.AppendLine( ".const MAP_HEADER_TILECOUNT                      = $01  // byte: number of tiles in compacted charset 0 (see the charset directory)" );
      sb.AppendLine( ".const MAP_HEADER_MAPCOUNT                       = $02  // byte: number of maps in the file (1 - one file per map)" );
      sb.AppendLine( ".const MAP_HEADER_START_MAP_INDEX                = $03  // byte: the file's starting map, an index into its per-map tables (0 - one file per map)" );
      sb.AppendLine();
      sb.AppendLine( "// Pointer tables (16-bit each) — file-relative offsets into the data section (add your load address at runtime):" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_TILES_WIDTH             = $04" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_TILES_HEIGHT            = $06" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_TILES_FLAGS             = $08" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_TILE_CHAR_OFFSET_LO     = $0A" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_TILE_CHAR_OFFSET_HI     = $0C" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_TILE_COLOR_OFFSET_LO    = $0E" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_TILE_COLOR_OFFSET_HI    = $10" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_WIDTH               = $12" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_HEIGHT              = $14" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_BG_COLOR            = $16" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_MC1_COLOR           = $18" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_MC2_COLOR           = $1A" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_MARKER_COUNT        = $1C" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_CHAR_GRID_LO        = $1E" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_CHAR_GRID_HI        = $20" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_COLOR_GRID_LO       = $22" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_COLOR_GRID_HI       = $24" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_PASSABLE_LO         = $26" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_PASSABLE_HI         = $28" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_MARKERS_LO          = $2A" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_MARKERS_HI          = $2C" );
      sb.AppendLine();
      sb.AppendLine( "// Entity section (v23):" );
      sb.AppendLine( ".const MAP_HEADER_ENTITY_STRIDE                  = $2E  // byte: entity record size" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_ENTITY_COUNT        = $2F" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_ENTITIES_LO         = $31" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_ENTITIES_HI         = $33" );
      sb.AppendLine();
      sb.AppendLine( "// Map strings section (v24): per-project named text scripts. The" );
      sb.AppendLine( "// MAP_STRING_LO / MAP_STRING_HI tables and the byte streams they" );
      sb.AppendLine( "// point to live IN this binary at the offsets below. Pass an index" );
      sb.AppendLine( "// (see map_strings.asm for the named index constants) to the message" );
      sb.AppendLine( "// renderer; it reads the address from MAP_STRING_LO/HI[index] and" );
      sb.AppendLine( "// walks the byte stream until END_OF_TEXT ($FF)." );
      sb.AppendLine( "// MAP_STRING_ID is a parallel byte table (one entry per string)" );
      sb.AppendLine( "// holding each string's authored numeric ID — scan it to map an" );
      sb.AppendLine( "// ID back to the index used with MAP_STRING_LO/HI." );
      sb.AppendLine( ".const MAP_HEADER_MAP_STRING_COUNT               = $35  // byte: number of strings" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_STRING_LO           = $36" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_STRING_HI           = $38" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_STRING_ID           = $3A" );
      sb.AppendLine();
      sb.AppendLine( "// Character sets (v29): a map project can hold several character sets," );
      sb.AppendLine( "// each with its own tile library. MAP_CHARSET_INDEX points at a byte" );
      sb.AppendLine( "// table (one entry per map) holding the COMPACTED index of the map's" );
      sb.AppendLine( "// character set; the charset directory has one MAP_CHARSET_SIZE record" );
      sb.AppendLine( "// per exported character set (see the record layout below). The legacy" );
      sb.AppendLine( "// TILECOUNT / TILES_* / TILE_*_OFFSET_* fields above mirror directory" );
      sb.AppendLine( "// entry 0 (the FIRST ENABLED set), so single-charset code keeps working" );
      sb.AppendLine( "// without reading the directory. See map_charsets.asm for the named" );
      sb.AppendLine( "// charset indices and map_names.asm for the named map IDs." );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_MAP_CHARSET_INDEX       = $3C" );
      sb.AppendLine( ".const MAP_HEADER_CHARSET_COUNT                  = $3E  // byte: number of character sets in the file (1 - the map's own)" );
      sb.AppendLine( ".const MAP_HEADER_OFFSET_CHARSET_DIRECTORY       = $3F" );
      sb.AppendLine( ".const MAP_HEADER_SIZE                           = $41  // total header length" );
      sb.AppendLine();
      sb.AppendLine( "// ====== Charset directory record layout (15 bytes per character set) ======" );
      sb.AppendLine( "// Byte offsets within one record; record N starts at" );
      sb.AppendLine( "// MAP_HEADER_OFFSET_CHARSET_DIRECTORY + N * MAP_CHARSET_SIZE. Every pointer" );
      sb.AppendLine( "// is file-relative, like the header's." );
      sb.AppendLine( ".const MAP_CHARSET_TILECOUNT                     = $00  // byte: number of tiles in this set" );
      sb.AppendLine( ".const MAP_CHARSET_OFFSET_TILES_WIDTH            = $01" );
      sb.AppendLine( ".const MAP_CHARSET_OFFSET_TILES_HEIGHT           = $03" );
      sb.AppendLine( ".const MAP_CHARSET_OFFSET_TILES_FLAGS            = $05" );
      sb.AppendLine( ".const MAP_CHARSET_OFFSET_TILE_CHAR_OFFSET_LO    = $07" );
      sb.AppendLine( ".const MAP_CHARSET_OFFSET_TILE_CHAR_OFFSET_HI    = $09" );
      sb.AppendLine( ".const MAP_CHARSET_OFFSET_TILE_COLOR_OFFSET_LO   = $0B" );
      sb.AppendLine( ".const MAP_CHARSET_OFFSET_TILE_COLOR_OFFSET_HI   = $0D" );
      sb.AppendLine( ".const MAP_CHARSET_SIZE                          = $0F  // bytes per directory record" );
      sb.AppendLine();
      sb.AppendLine( "// ====== Marker record layout (11 bytes per marker) ======" );
      sb.AppendLine( "// Byte offsets within a single marker record." );
      sb.AppendLine( "// Use MAP_MARKER_SIZE to advance between records." );
      sb.AppendLine( ".const MAP_MARKER_TAG                            = $00" );
      sb.AppendLine( ".const MAP_MARKER_X                              = $01" );
      sb.AppendLine( ".const MAP_MARKER_Y                              = $02" );
      sb.AppendLine( ".const MAP_MARKER_VALUE1                         = $03" );
      sb.AppendLine( ".const MAP_MARKER_VALUE2                         = $04" );
      sb.AppendLine( ".const MAP_MARKER_FLAGS                          = $05  // bit flags — see masks below" );
      sb.AppendLine( ".const MAP_MARKER_GROUP_ID                       = $06" );
      sb.AppendLine( ".const MAP_MARKER_LINK_TO_ID                     = $07  // trigger-chain: next marker to fire" );
      sb.AppendLine( ".const MAP_MARKER_LINK_ID                        = $08  // trigger-chain: this marker's link id" );
      sb.AppendLine( ".const MAP_MARKER_VALUE3                         = $09  // third per-marker value (appended; default 0)" );
      sb.AppendLine( ".const MAP_MARKER_VALUE4                         = $0A  // fourth per-marker value (appended; default 0)" );
      sb.AppendLine( ".const MAP_MARKER_SIZE                           = $0B  // bytes per marker" );
      sb.AppendLine();
      sb.AppendLine( "// MAP_MARKER_FLAGS bit masks. Test with AND, set with ORA." );
      sb.AppendLine( ".const MAP_MARKER_FLAGS_MASK_ENABLED             = %0000_0001" );
      sb.AppendLine( ".const MAP_MARKER_FLAGS_MASK_TRIGGERED           = %0000_0010" );
      sb.AppendLine( ".const MAP_MARKER_FLAGS_MASK_AUTO_DISABLE_GROUP  = %0000_0100  // when this marker triggers, disable every marker with the same MAP_MARKER_GROUP_ID" );
      sb.AppendLine( "// Inverse masks: AND with these to CLEAR the corresponding bit." );
      sb.AppendLine( "// e.g. LDA flags : AND MAP_MARKER_FLAGS_CLEAR_ENABLED : STA flags" );
      sb.AppendLine( ".const MAP_MARKER_FLAGS_CLEAR_ENABLED            = %1111_1110" );
      sb.AppendLine( ".const MAP_MARKER_FLAGS_CLEAR_TRIGGERED          = %1111_1101" );
      sb.AppendLine( ".const MAP_MARKER_FLAGS_CLEAR_AUTO_DISABLE_GROUP = %1111_1011" );
      sb.AppendLine();
      sb.AppendLine( "// ====== Entity record layout (11 bytes per entity) ======" );
      sb.AppendLine( "// Byte offsets within a single entity record." );
      sb.AppendLine( "// Use MAP_ENTITY_SIZE to advance between records." );
      sb.AppendLine( ".const MAP_ENTITY_INDEX                          = $00  // per-map, post-sort, zero-based position" );
      sb.AppendLine( ".const MAP_ENTITY_TAG                            = $01" );
      sb.AppendLine( ".const MAP_ENTITY_X                              = $02" );
      sb.AppendLine( ".const MAP_ENTITY_Y                              = $03" );
      sb.AppendLine( ".const MAP_ENTITY_TILE                           = $04  // index into the tile tables of the map's character set" );
      sb.AppendLine( ".const MAP_ENTITY_VALUE1                         = $05" );
      sb.AppendLine( ".const MAP_ENTITY_VALUE2                         = $06" );
      sb.AppendLine( ".const MAP_ENTITY_ENABLED                        = $07" );
      sb.AppendLine( ".const MAP_ENTITY_TRIGGERED                      = $08" );
      sb.AppendLine( ".const MAP_ENTITY_PROPS_LO                       = $09  // file-relative offset of the type's archetype property record (lo)" );
      sb.AppendLine( ".const MAP_ENTITY_PROPS_HI                       = $0A  // (hi) - add the load address; ENTITY_PROP_* in the entity labels are the offsets into the record" );
      sb.AppendLine( ".const MAP_ENTITY_SIZE                           = $0B  // bytes per entity" );
      return sb.ToString();
    }



    /// <summary>
    /// Generates a KickAssembler constants file mapping marker-type export
    /// symbols to their tag IDs. <paramref name="UserPrefix"/> is inserted
    /// verbatim at the top of the file (e.g. for includes).
    /// </summary>
    public string GenerateMarkerLabelsAsm( string UserPrefix = null )
    {
      var sb = new StringBuilder();
      if ( !string.IsNullOrEmpty( UserPrefix ) )
      {
        sb.AppendLine( UserPrefix );
        if ( !UserPrefix.EndsWith( "\n" ) )
        {
          sb.AppendLine();
        }
      }
      sb.AppendLine( "// Auto-generated by C64Studio on game-binary export." );
      sb.AppendLine( "// Maps marker-type ExportSymbols to their TagIDs." );
      sb.AppendLine( "// Do not edit by hand — regenerated on every export." );
      sb.AppendLine();

      // Order by TagID for readability and stable diffs across exports.
      var ordered = new List<MarkerType>( MarkerTypes );
      ordered.Sort( ( a, b ) => a.TagID.CompareTo( b.TagID ) );

      int emitted = 0;
      foreach ( var mt in ordered )
      {
        if ( string.IsNullOrEmpty( mt.ExportSymbol ) )
        {
          continue;
        }
        sb.AppendLine( ".const MARKER_" + mt.ExportSymbol.PadRight( 32 )
                     + " = $" + ( mt.TagID & 0xff ).ToString( "X2" )
                     + "  // " + mt.Name );
        ++emitted;
      }
      if ( emitted == 0 )
      {
        sb.AppendLine( "// (no marker types defined an ExportSymbol)" );
      }

      // Also emit the unassigned ones as commented hints so users see what's missing.
      bool headerWritten = false;
      foreach ( var mt in ordered )
      {
        if ( !string.IsNullOrEmpty( mt.ExportSymbol ) )
        {
          continue;
        }
        if ( !headerWritten )
        {
          sb.AppendLine();
          sb.AppendLine( "// Marker types without an ExportSymbol (set one in the Markers tab):" );
          headerWritten = true;
        }
        sb.AppendLine( "// " + mt.Name + " -> tag $" + ( mt.TagID & 0xff ).ToString( "X2" ) );
      }

      return sb.ToString();
    }



    /// <summary>
    /// Generates a KickAssembler constants file mapping entity-type export
    /// symbols to their tag IDs. <paramref name="UserPrefix"/> is inserted
    /// verbatim at the top of the file (e.g. for includes).
    /// </summary>
    public string GenerateEntityLabelsAsm( string UserPrefix = null )
    {
      var sb = new StringBuilder();
      if ( !string.IsNullOrEmpty( UserPrefix ) )
      {
        sb.AppendLine( UserPrefix );
        if ( !UserPrefix.EndsWith( "\n" ) )
        {
          sb.AppendLine();
        }
      }
      sb.AppendLine( "// Auto-generated by C64Studio on game-binary export." );
      sb.AppendLine( "// Maps entity-type ExportSymbols to their TagIDs." );
      sb.AppendLine( "// Do not edit by hand — regenerated on every export." );
      sb.AppendLine();

      var ordered = new List<EntityType>( EntityTypes );
      ordered.Sort( ( a, b ) => a.TagID.CompareTo( b.TagID ) );

      int emitted = 0;
      foreach ( var et in ordered )
      {
        if ( string.IsNullOrEmpty( et.ExportSymbol ) )
        {
          continue;
        }
        sb.AppendLine( ".const ENTITY_" + et.ExportSymbol.PadRight( 32 )
                     + " = $" + ( et.TagID & 0xff ).ToString( "X2" )
                     + "  // " + et.Name );
        ++emitted;
      }
      if ( emitted == 0 )
      {
        sb.AppendLine( "// (no entity types defined an ExportSymbol)" );
      }

      bool headerWritten = false;
      foreach ( var et in ordered )
      {
        if ( !string.IsNullOrEmpty( et.ExportSymbol ) )
        {
          continue;
        }
        if ( !headerWritten )
        {
          sb.AppendLine();
          sb.AppendLine( "// Entity types without an ExportSymbol (set one in the Entities tab):" );
          headerWritten = true;
        }
        sb.AppendLine( "// " + et.Name + " -> tag $" + ( et.TagID & 0xff ).ToString( "X2" ) );
      }

      AppendEntityPropertyLabelsAsm( sb );
      return sb.ToString();
    }



    /// <summary>
    /// The archetype property section of the entity labels sidecar: the
    /// record size and, per property in record order, its byte offset
    /// (ENTITY_PROP_&lt;symbol&gt;) and, for a BOOL, its bit mask
    /// (ENTITY_PROP_&lt;symbol&gt;_MASK). A property the export would reject
    /// (GetEntityPropertyErrors) is written as a comment instead.
    /// </summary>
    private void AppendEntityPropertyLabelsAsm( StringBuilder sb )
    {
      int recordSize;
      var fields = EntityPropertyLayout( out recordSize );

      sb.AppendLine();
      sb.AppendLine( "// ====== Entity archetype properties ======" );
      sb.AppendLine( "// Every entity type has one property record in each map file that places" );
      sb.AppendLine( "// it. MAP_ENTITY_PROPS_LO/HI of an entity record hold the file-relative" );
      sb.AppendLine( "// offset of its type's record (add the map file's load address). A value:" );
      sb.AppendLine( "//   ldy #ENTITY_PROP_<SYMBOL> : lda (ptr),y        (a word's high byte is at +1)" );
      sb.AppendLine( "// a flag:" );
      sb.AppendLine( "//   ldy #ENTITY_PROP_<SYMBOL> : lda (ptr),y : and #ENTITY_PROP_<SYMBOL>_MASK" );
      sb.AppendLine( ".const ENTITY_PROPS_SIZE" + "".PadRight( 32 ) + " = $" + recordSize.ToString( "X2" ) + "  // bytes per record" );
      if ( fields.Count == 0 )
      {
        sb.AppendLine( "// (no entity properties defined)" );
        return;
      }

      var labelRegex = new System.Text.RegularExpressions.Regex( "^[A-Za-z_][A-Za-z0-9_]*$" );
      var seen = new HashSet<string>( StringComparer.Ordinal );
      foreach ( var field in fields )
      {
        var    property = field.Property;
        string symbol   = property.ExportSymbol ?? "";
        string kind     = ( property.Kind == EntityPropertyKind.WORD ) ? "word"
                        : ( property.Kind == EntityPropertyKind.BOOL ) ? "flag" : "byte";
        if ( ( symbol.Length == 0 )
        ||   ( !labelRegex.IsMatch( symbol ) )
        ||   ( !seen.Add( symbol ) ) )
        {
          sb.AppendLine( "// SKIPPED '" + property.Name + "' (" + kind + " at $" + field.Offset.ToString( "X2" )
                       + "): export symbol '" + symbol + "' is empty, not a label or used twice" );
          continue;
        }
        sb.AppendLine( ".const ENTITY_PROP_" + symbol.PadRight( 32 )
                     + " = $" + field.Offset.ToString( "X2" )
                     + "  // " + property.Name + " (" + kind + ")" );
        if ( field.BitMask != 0 )
        {
          sb.AppendLine( ".const ENTITY_PROP_" + ( symbol + "_MASK" ).PadRight( 32 )
                       + " = %" + Convert.ToString( field.BitMask, 2 ).PadLeft( 8, '0' ) );
        }
      }
    }



    /// <summary>
    /// Generates a KickAssembler-compatible sidecar containing every named
    /// <see cref="MapString"/> as a Dreadhold-style byte stream, plus the
    /// MAP_STRING_LO / MAP_STRING_HI pointer tables and one
    /// <c>.const &lt;Label&gt; = &lt;index&gt;</c> per emitted message.
    /// <paramref name="UserPrefix"/> is inserted verbatim at the top of the
    /// file (e.g. for <c>#import</c>s of the COLOR_*/END_OF_LINE/PRESS_FIRE/
    /// CLEAR_TEXT_AREA/END_OF_TEXT constants the consuming project provides).
    ///
    /// Messages whose Label is empty or not a valid asm identifier are
    /// skipped with a comment in the output (and excluded from both the
    /// constants block and the pointer tables).
    /// </summary>
    public string GenerateMapStringsAsm( string UserPrefix = null )
    {
      var sb = new StringBuilder();
      if ( !string.IsNullOrEmpty( UserPrefix ) )
      {
        sb.AppendLine( UserPrefix );
        if ( !UserPrefix.EndsWith( "\n" ) )
        {
          sb.AppendLine();
        }
      }
      sb.AppendLine( "// Auto-generated Map Strings" );
      sb.AppendLine();

      if ( MapStrings.Count == 0 )
      {
        sb.AppendLine( "// (no map strings defined)" );
        return sb.ToString();
      }

      // Walk the EXPORT list — the same filtered set the binary writes —
      // so indices in this sidecar align with the binary's MAP_STRING_LO /
      // _HI / _ID tables. Strings skipped as unused (no SHOW_MAP_MESSAGE
      // marker references their StringID) are listed as comments so their
      // absence is visible and greppable. Labels that aren't valid asm
      // identifiers — or that collide with an earlier label — get a
      // SKIPPED comment instead of a .const line, but the underlying
      // message is still in the binary at the same index.
      var exportStrings = GetMapStringsForExport();
      if ( exportStrings.Count < MapStrings.Count )
      {
        foreach ( var ms in MapStrings )
        {
          if ( !exportStrings.Contains( ms ) )
          {
            sb.AppendLine( "// skipped (unused, no message marker references ID "
                         + ms.StringID + "): '"
                         + ( string.IsNullOrEmpty( ms.Label ) ? "(no label)" : ms.Label ) + "'" );
          }
        }
        sb.AppendLine();
      }

      var labelRegex = new System.Text.RegularExpressions.Regex( "^[A-Za-z_][A-Za-z0-9_]*$" );
      var seenLabels = new HashSet<string>( StringComparer.Ordinal );

      for ( int i = 0; i < exportStrings.Count; ++i )
      {
        var ms = exportStrings[i];
        string label = ms.Label ?? "";
        if ( string.IsNullOrEmpty( label ) )
        {
          sb.AppendLine( "// index " + i + ": (no label) — reference by raw index." );
          continue;
        }
        if ( !labelRegex.IsMatch( label ) )
        {
          sb.AppendLine( "// index " + i + ": SKIPPED label '" + label
                       + "' — not a valid asm identifier; reference by raw index." );
          continue;
        }
        if ( !seenLabels.Add( label ) )
        {
          sb.AppendLine( "// index " + i + ": SKIPPED label '" + label
                       + "' — duplicate of an earlier entry; reference by raw index." );
          continue;
        }
        sb.AppendLine( ".const " + label.PadRight( 32 ) + " = " + i );
      }

      return sb.ToString();
    }



    /// <summary>
    /// The marker type NAME that ties markers to map strings: a marker of
    /// this type shows the map string whose StringID equals the marker's
    /// Value1 (mirroring TRIGGER_SPRITE_ANIM's Value1 = animation-id
    /// convention). The type itself is project data — defined by the user
    /// in the Markers tab, resolved here by name.
    /// </summary>
    public const string MARKER_TYPE_SHOW_MAP_MESSAGE = "SHOW_MAP_MESSAGE";

    /// <summary>
    /// The second message-displaying marker type: a BUMPABLE_MARKER whose
    /// Value1 == 1 shows the map string whose StringID equals the marker's
    /// VALUE2 (Value1 selects the bumpable behavior; other Value1 variants
    /// don't reference strings, so their Value2 means something else and
    /// must not count as a string reference).
    /// </summary>
    public const string MARKER_TYPE_BUMPABLE_MARKER = "BUMPABLE_MARKER";

    /// <summary>The BUMPABLE_MARKER Value1 variant that displays a map string (from Value2).</summary>
    public const byte BUMPABLE_VARIANT_SHOW_MESSAGE = 1;



    /// <summary>
    /// How many message-displaying markers across ALL maps reference each
    /// StringID (key = StringID, value = reference count; ids nobody
    /// references have no entry). Two marker shapes count:
    ///   SHOW_MAP_MESSAGE                  → StringID in Value1
    ///   BUMPABLE_MARKER with Value1 == 1  → StringID in Value2
    /// Returns NULL when the project defines NEITHER type — that means
    /// "usage unknown", and callers must NOT treat it as "everything is
    /// unused" (the export would silently drop every string).
    /// </summary>
    public Dictionary<int, int> ComputeMapStringUsage()
    {
      return ComputeMapStringUsage( Maps );
    }



    /// <summary>ComputeMapStringUsage over the given maps only (null = the project has neither message marker type).</summary>
    public Dictionary<int, int> ComputeMapStringUsage( IEnumerable<Map> UsedOn )
    {
      // Aggregate across ALL types carrying the magic names — the editor
      // doesn't enforce unique marker-type names, and binding to only the
      // first match would silently drop strings referenced through an
      // accidental duplicate type from the binary.
      var messageTypeIDs  = new HashSet<int>();
      var bumpableTypeIDs = new HashSet<int>();
      foreach ( var type in MarkerTypes )
      {
        if ( type.Name == MARKER_TYPE_SHOW_MAP_MESSAGE )
        {
          messageTypeIDs.Add( type.ID );
        }
        else if ( type.Name == MARKER_TYPE_BUMPABLE_MARKER )
        {
          bumpableTypeIDs.Add( type.ID );
        }
      }
      if ( ( messageTypeIDs.Count == 0 )
      &&   ( bumpableTypeIDs.Count == 0 ) )
      {
        return null;
      }

      var usage = new Dictionary<int, int>();
      foreach ( var map in UsedOn )
      {
        foreach ( var marker in map.Markers )
        {
          if ( messageTypeIDs.Contains( marker.Type ) )
          {
            usage.TryGetValue( marker.Value1, out int count );
            usage[marker.Value1] = count + 1;
          }
          else if ( ( bumpableTypeIDs.Contains( marker.Type ) )
          &&        ( marker.Value1 == BUMPABLE_VARIANT_SHOW_MESSAGE ) )
          {
            usage.TryGetValue( marker.Value2, out int count );
            usage[marker.Value2] = count + 1;
          }
        }
      }
      return usage;
    }



    /// <summary>
    /// The lowest String ID from 1 to 255 that no map string holds, or -1
    /// when all of them are taken. 0 is never handed out: a message marker
    /// whose value was never set points at 0 (the marker placement defaults
    /// are 0), so a string with ID 0 would be shown by - and counted as used
    /// by - every such marker. Same start-at-1 rule as the editor's other
    /// free-ID searches (marker and entity Tag IDs, tile group IDs, marker
    /// values). Exclude (the string being reassigned) does not count as
    /// taken, so a string already holding the lowest free ID keeps it.
    /// </summary>
    public int FindFreeMapStringID( MapString Exclude )
    {
      var inUse = new HashSet<int>();
      foreach ( var ms in MapStrings )
      {
        if ( ms == Exclude )
        {
          continue;
        }
        inUse.Add( ms.StringID );
      }
      for ( int id = 1; id <= 255; ++id )
      {
        if ( !inUse.Contains( id ) )
        {
          return id;
        }
      }
      return -1;
    }



    /// <summary>
    /// Strings included in the binary export, in source order. UNUSED
    /// strings — StringIDs no message-displaying marker (SHOW_MAP_MESSAGE,
    /// or BUMPABLE_MARKER with Value1 == 1) references in any map — are
    /// omitted; the runtime resolves strings through the MAP_STRING_ID
    /// table, so surviving strings keep working even though their table
    /// indices shift. When the project has neither message marker type,
    /// usage is unknowable and EVERY string exports (the pre-filter
    /// behavior). Labels stay editor metadata: invalid ones still get a
    /// binary slot, they just don't get a .const line in the sidecar.
    /// </summary>
    public List<MapString> GetMapStringsForExport()
    {
      return MapStringsUsedBy( ComputeMapStringUsage() );
    }



    /// <summary>
    /// The strings ONE map's file carries: those its own message markers show
    /// (or every string when the project has neither message marker type),
    /// in source order, with their authored String IDs.
    /// </summary>
    public List<MapString> GetMapStringsForExport( Map Map )
    {
      return MapStringsUsedBy( ComputeMapStringUsage( new List<Map>() { Map } ) );
    }



    private List<MapString> MapStringsUsedBy( Dictionary<int, int> usage )
    {
      if ( usage == null )
      {
        return new List<MapString>( MapStrings );
      }
      var result = new List<MapString>();
      foreach ( var ms in MapStrings )
      {
        if ( ( usage.TryGetValue( ms.StringID, out int count ) )
        &&   ( count > 0 ) )
        {
          result.Add( ms );
        }
      }
      return result;
    }



    /// <summary>
    /// Pre-export validation hook. Returns the per-message problems the
    /// user might want to know about: labels that aren't valid asm
    /// identifiers, and duplicate labels. Empty labels are NOT flagged
    /// — they're intentional (a string the user references by raw
    /// index). Used by the export form to surface a single Yes/No
    /// prompt before the binary write. Walks the EXPORT list (the same
    /// filtered set the binary and sidecar use) so the reported indices
    /// match the sidecar's, an unused string's bad label doesn't block
    /// the export, and duplicate detection agrees with the sidecar's.
    /// </summary>
    public List<string> GetMapStringLabelWarnings()
    {
      var warnings  = new List<string>();
      var labelRegex = new System.Text.RegularExpressions.Regex( "^[A-Za-z_][A-Za-z0-9_]*$" );
      var seen      = new HashSet<string>( StringComparer.Ordinal );
      var exportStrings = GetMapStringsForExport();
      for ( int i = 0; i < exportStrings.Count; ++i )
      {
        string label = exportStrings[i].Label ?? "";
        if ( string.IsNullOrEmpty( label ) ) continue;
        if ( !labelRegex.IsMatch( label ) )
        {
          warnings.Add( "index " + i + ": '" + label + "' — not a valid asm identifier" );
        }
        else if ( !seen.Add( label ) )
        {
          warnings.Add( "index " + i + ": '" + label + "' — duplicate of earlier label" );
        }
      }
      return warnings;
    }



    /// <summary>
    /// Markers whose "Link to ID" points at their own ID (LinkToID == LinkID,
    /// both non-zero) — a self-referential trigger link, which is always a
    /// mistake (at runtime the marker would re-queue itself forever). Each entry
    /// locates the offending marker (map, name, position, id) for the export
    /// validation message. Empty list = none. A marker with no link (LinkToID 0)
    /// or no id (LinkID 0) is never flagged.
    /// </summary>
    public List<string> GetMarkerSelfLinkWarnings()
    {
      var warnings = new List<string>();
      for ( int m = 0; m < Maps.Count; ++m )
      {
        var map = Maps[m];
        foreach ( var marker in map.Markers )
        {
          if ( ( marker.LinkToID != 0 )
          &&   ( marker.LinkToID == marker.LinkID ) )
          {
            warnings.Add( "map " + ( m + 1 ) + " (" + ( map.Name ?? "" ) + "), marker '"
              + ( marker.Name ?? "" ) + "' at (" + marker.X + "," + marker.Y
              + ") — Link to ID " + marker.LinkToID + " equals its own ID" );
          }
        }
      }
      return warnings;
    }



    /// <summary>
    /// Build the runtime byte stream for one <see cref="MapString"/>. The
    /// format is the one Dreadhold's renderer consumes:
    ///   per non-empty line: [ControlCode] [screen codes...] [Terminator]
    ///   per blank middle line: [Terminator]
    ///   optional [CLEAR_TEXT_AREA]
    ///   [END_OF_TEXT] (mandatory)
    ///
    /// Terminator is END_OF_LINE ($FD), PRESS_FIRE ($FC) or
    /// SHOW_NEXT_PAGE_MARKER ($FA) — the runtime's "more text follows"
    /// marker, emitted in the same per-line position as the other two.
    ///
    /// ControlCode is the line's leading byte (game_message.asm's "line
    /// color"). $00..$0F set the foreground color; $10..$1F are reserved
    /// for future runtime extensions but already round-trip through the
    /// project file.
    ///
    /// Text is plain — no inline tokens. Each char becomes one screen
    /// code via the per-project lowercase / uppercase / numbers offsets,
    /// plus the fixed C64 punctuation map. Chars that don't have a known
    /// mapping are skipped (matches the editor preview).
    /// </summary>
    public static GR.Memory.ByteBuffer BuildMapStringByteStream(
      MapString Msg, int LowerStart, int UpperStart, int NumbersStart, int TextAreaWidth )
    {
      var buf = new GR.Memory.ByteBuffer();
      if ( TextAreaWidth < 1 ) TextAreaWidth = 1;

      // Each of the 5 line slots has 3 independently-optional pieces:
      //   ControlCode (leading byte) — skipped if MAP_STRING_NO_CONTROL_CODE.
      //   Text       (screen codes)   — skipped if empty (no null byte).
      //     Padded with leading spaces here for Center / Right justification
      //     so the runtime can write the bytes straight to screen RAM.
      //   Terminator (trailing byte)  — skipped if MAP_STRING_NO_TERMINATOR.
      // A line where all three are skipped emits no bytes at all, letting
      // the user "skip a line" by setting everything to None.
      for ( int li = 0; li < 5; ++li )
      {
        var line = Msg.Lines[li];
        if ( line.ControlCode != MAP_STRING_NO_CONTROL_CODE )
        {
          buf.AppendU8( line.ControlCode );
        }
        string text = line.Text ?? "";
        if ( text.Length > 0 )
        {
          int pad = 0;
          int slack = TextAreaWidth - text.Length;
          if ( slack > 0 )
          {
            if ( line.Justification == MAP_STRING_JUSTIFY_CENTER )      pad = slack / 2;
            else if ( line.Justification == MAP_STRING_JUSTIFY_RIGHT )  pad = slack;
          }
          // Spaces at $20 — fixed C64 punctuation table, independent of charset offsets.
          for ( int p = 0; p < pad; ++p )
          {
            buf.AppendU8( 0x20 );
          }
          for ( int p = 0; p < text.Length; ++p )
          {
            EmitMapStringTextChar( buf, text[p], LowerStart, UpperStart, NumbersStart );
          }
        }
        if ( line.Terminator != MAP_STRING_NO_TERMINATOR )
        {
          buf.AppendU8( line.Terminator );
        }
      }

      if ( Msg.ClearTextAreaAtEnd )
      {
        buf.AppendU8( MAP_STRING_CLEAR_TEXT_AREA );
      }
      buf.AppendU8( MAP_STRING_END_OF_TEXT );
      return buf;
    }



    /// <summary>
    /// Convert a single authored char to its on-screen byte value and
    /// append it to <paramref name="Buf"/>. Skips chars that don't have a
    /// known C64 mapping (matches the preview's "unsupported chars are
    /// invisible" behavior — the user sees in the preview what the
    /// runtime will draw, byte-for-byte).
    /// </summary>
    private static void EmitMapStringTextChar( GR.Memory.ByteBuffer Buf, char Ch,
                                               int LowerStart, int UpperStart, int NumbersStart )
    {
      int sc;
      if ( Ch >= 'A' && Ch <= 'Z' )      sc = Ch - 'A' + UpperStart;
      else if ( Ch >= 'a' && Ch <= 'z' ) sc = Ch - 'a' + LowerStart;
      else if ( Ch >= '0' && Ch <= '9' ) sc = Ch - '0' + NumbersStart;
      else if ( Ch == ' ' )  sc = 0x20;
      else if ( Ch == '!' )  sc = 0x21;
      else if ( Ch == '"' )  sc = 0x22;
      else if ( Ch == '#' )  sc = 0x23;
      else if ( Ch == '$' )  sc = 0x24;
      else if ( Ch == '%' )  sc = 0x25;
      else if ( Ch == '&' )  sc = 0x26;
      else if ( Ch == '\'' ) sc = 0x27;
      else if ( Ch == '(' )  sc = 0x28;
      else if ( Ch == ')' )  sc = 0x29;
      else if ( Ch == '*' )  sc = 0x2A;
      else if ( Ch == '+' )  sc = 0x2B;
      else if ( Ch == ',' )  sc = 0x2C;
      else if ( Ch == '-' )  sc = 0x2D;
      else if ( Ch == '.' )  sc = 0x2E;
      else if ( Ch == '/' )  sc = 0x2F;
      else if ( Ch == ':' )  sc = 0x3A;
      else if ( Ch == ';' )  sc = 0x3B;
      else if ( Ch == '<' )  sc = 0x3C;
      else if ( Ch == '=' )  sc = 0x3D;
      else if ( Ch == '>' )  sc = 0x3E;
      else if ( Ch == '?' )  sc = 0x3F;
      else if ( Ch == '@' )  sc = 0x00;
      else if ( Ch == '[' )  sc = 0x1B;
      else if ( Ch == ']' )  sc = 0x1D;
      else return;

      // Clamp into a byte. Out-of-range offsets the user might have set
      // wrap rather than overflow (255 is the highest valid screen code).
      if ( sc < 0 ) sc = 0;
      if ( sc > 255 ) sc = 255;
      Buf.AppendU8( (byte)sc );
    }



    [System.Obsolete( "Superseded by ExportAsGameBinary; will be removed." )]
    public bool ExportSparseTileAndMapData( bool Vertical, out string ExportData, string LabelPrefix, bool WrapData, int WrapByteCount, string DataByteDirective, bool EmptyTileCompression, int EmptyTileIndex, bool AddFilenamespace, string Filenamespace, bool WrapMapData, int CharsetIndex = 0 )
    {
      // The single TILESET block describes ONE charset (default: charset 0);
      // maps bound to another charset reference tiles outside it — the
      // per-map blocks below resolve each map's own charset.
      var tiles = CharsetAt( CharsetIndex ).Tiles;
      // Maps flagged "not exported" are skipped — same rule as the game binary.
      var exportMaps = ExportedMaps();
      StringBuilder sb = new StringBuilder();

      if ( Settings.Assembly.AddFilenamespace )
      {
        sb.Append( ".filenamespace " );
        sb.AppendLine( Settings.Assembly.Filenamespace );
        if ( !string.IsNullOrEmpty( Settings.Assembly.PrefixCode ) )
        {
          sb.AppendLine( Settings.Assembly.PrefixCode );
        }
        sb.AppendLine();
      }
      else if ( !string.IsNullOrEmpty( Settings.Assembly.PrefixCode ) )
      {
        sb.AppendLine( Settings.Assembly.PrefixCode );
        sb.AppendLine();
      }

      string labelSuffix = "";
      if ( Settings.Assembly.IncludeSemicolonAfterSimpleLabels )
      {
        labelSuffix = ":";
      }

      // tiles Data
      string[] colorNames = new string[] {
        "black", "white", "red", "cyan", "purple", "green", "blue", "yellow",
        "orange", "brown", "light red", "dark grey", "grey", "light green", "light blue", "light grey"
      };

      string[]  colorLabels = { "TILESET_BG_COLOR", "TILESET_MC1_COLOR", "TILESET_MC2_COLOR" };
      string[]  commentLabels = { "background color", "multicolor 1", "multicolor 2" };
      int[]     colors = { BackgroundColor, MultiColor1, MultiColor2 };

      if ( Settings.Assembly.ExportTilesetColors )
      {
        for ( int i = 0; i < 3; ++i )
        {
          int     colorIndex = colors[i] & 0x0f;

          string    line = colorLabels[i] + labelSuffix + " " + DataByteDirective + " $" + colorIndex.ToString( "X2" );

          if ( ( Settings.Assembly.MapSizeCommentEnabled ) && ( !string.IsNullOrEmpty( Settings.Assembly.CommentChars ) ) )
          {
            line += " " + Settings.Assembly.CommentChars + " " + commentLabels[i] + " = ";

            if ( colorIndex < 16 )
            {
              line += colorNames[colorIndex];
            }
            else
            {
              line += "unknown";
            }
          }
          sb.AppendLine( line );
        }
        sb.AppendLine();
      }

      sb.AppendLine( "TILE_COUNT" + labelSuffix + " " + DataByteDirective + " $" + tiles.Count.ToString( "X2" ) );
      sb.AppendLine( "MAP_COUNT" + labelSuffix + " " + DataByteDirective + " $" + exportMaps.Count.ToString( "X2" ) );
      sb.AppendLine();

      // Map Data
      if ( ( Settings.Assembly.MapSizeCommentEnabled ) && ( !string.IsNullOrEmpty( Settings.Assembly.CommentChars ) ) )
      {
        sb.AppendLine( Settings.Assembly.CommentChars + " map data" );
      }

      // Global Map Tables
      // MAPS_WIDTH
      sb.AppendLine( LabelPrefix + "MAPS_WIDTH" + labelSuffix );
      GR.Memory.ByteBuffer mapWidths = new GR.Memory.ByteBuffer();
      for ( int i = 0; i < exportMaps.Count; ++i )
      {
        mapWidths.AppendU8( (byte)exportMaps[i].Tiles.Width );
      }
      sb.AppendLine( Util.ToASMData( mapWidths, WrapData, WrapByteCount, DataByteDirective ) );
      sb.AppendLine();

      // MAPS_HEIGHT
      sb.AppendLine( LabelPrefix + "MAPS_HEIGHT" + labelSuffix );
      GR.Memory.ByteBuffer mapHeights = new GR.Memory.ByteBuffer();
      for ( int i = 0; i < exportMaps.Count; ++i )
      {
        mapHeights.AppendU8( (byte)exportMaps[i].Tiles.Height );
      }
      sb.AppendLine( Util.ToASMData( mapHeights, WrapData, WrapByteCount, DataByteDirective ) );
      sb.AppendLine();

      if ( Settings.Assembly.ExportMapColors )
      {
        // MAPS_BG_COLOR
        sb.AppendLine( LabelPrefix + "MAPS_BG_COLOR" + labelSuffix );
        GR.Memory.ByteBuffer mapBGColors = new GR.Memory.ByteBuffer();
        for ( int i = 0; i < exportMaps.Count; ++i )
        {
          int effectiveBGColor = exportMaps[i].AlternativeBackgroundColor;
          if ( effectiveBGColor == -1 ) effectiveBGColor = BackgroundColor;
          mapBGColors.AppendU8( (byte)( effectiveBGColor & 0x0f ) );
        }
        sb.AppendLine( Util.ToASMData( mapBGColors, WrapData, WrapByteCount, DataByteDirective ) );
        sb.AppendLine();

        // MAPS_MC1_COLOR
        sb.AppendLine( LabelPrefix + "MAPS_MC1_COLOR" + labelSuffix );
        GR.Memory.ByteBuffer mapMC1Colors = new GR.Memory.ByteBuffer();
        for ( int i = 0; i < exportMaps.Count; ++i )
        {
          int effectiveMC1 = exportMaps[i].AlternativeMultiColor1;
          if ( effectiveMC1 == -1 ) effectiveMC1 = Charsets[0].Charset.Colors.MultiColor1;
          mapMC1Colors.AppendU8( (byte)( effectiveMC1 & 0x0f ) );
        }
        sb.AppendLine( Util.ToASMData( mapMC1Colors, WrapData, WrapByteCount, DataByteDirective ) );
        sb.AppendLine();

        // MAPS_MC2_COLOR
        sb.AppendLine( LabelPrefix + "MAPS_MC2_COLOR" + labelSuffix );
        GR.Memory.ByteBuffer mapMC2Colors = new GR.Memory.ByteBuffer();
        for ( int i = 0; i < exportMaps.Count; ++i )
        {
          int effectiveMC2 = exportMaps[i].AlternativeMultiColor2;
          if ( effectiveMC2 == -1 ) effectiveMC2 = Charsets[0].Charset.Colors.MultiColor2;
          mapMC2Colors.AppendU8( (byte)( effectiveMC2 & 0x0f ) );
        }
        sb.AppendLine( Util.ToASMData( mapMC2Colors, WrapData, WrapByteCount, DataByteDirective ) );
        sb.AppendLine();
      }

      if ( ( Settings.Assembly.MapSizeCommentEnabled ) && ( !string.IsNullOrEmpty( Settings.Assembly.CommentChars ) ) )
      {
        for ( int i = 0; i < tiles.Count; ++i )
        {
          sb.AppendLine( Settings.Assembly.CommentChars + " " + i.ToString( "D2" ) + ": " + tiles[i].Name );
        }
        sb.AppendLine();
      }

      GR.Memory.ByteBuffer tileWidths = new GR.Memory.ByteBuffer();
      GR.Memory.ByteBuffer tileHeights = new GR.Memory.ByteBuffer();

      foreach ( var tile in tiles )
      {
        tileWidths.AppendU8( (byte)tile.Chars.Width );
        tileHeights.AppendU8( (byte)tile.Chars.Height );
      }

      sb.AppendLine( LabelPrefix + "TILES_WIDTH" + labelSuffix );
      sb.AppendLine( Util.ToASMData( tileWidths, WrapData, WrapByteCount, DataByteDirective ) );
      sb.AppendLine();

      sb.AppendLine( LabelPrefix + "TILES_HEIGHT" + labelSuffix );
      sb.AppendLine( Util.ToASMData( tileHeights, WrapData, WrapByteCount, DataByteDirective ) );
      sb.AppendLine();

      sb.AppendLine( LabelPrefix + "TILES_FLAGS" + labelSuffix );
      GR.Memory.ByteBuffer tileFlags = new GR.Memory.ByteBuffer();
      foreach ( var tile in tiles )
      {
        tileFlags.AppendU8( (byte)( tile.Passable ? 1 : 0 ) );
      }
      sb.AppendLine( Util.ToASMData( tileFlags, WrapData, WrapByteCount, DataByteDirective ) );
      sb.AppendLine();

      sb.AppendLine( LabelPrefix + "TILES_CHAR_DATA" + labelSuffix );
      for ( int i = 0; i < tiles.Count; ++i )
      {
        var tile = tiles[i];
        sb.Append( LabelPrefix + "TILE_CHAR_" + i.ToString( "D2" ) + labelSuffix + " " );
        
        GR.Memory.ByteBuffer charData = new GR.Memory.ByteBuffer();
        for ( int y = 0; y < tile.Chars.Height; ++y )
        {
          for ( int x = 0; x < tile.Chars.Width; ++x )
          {
            charData.AppendU8( tile.Chars[x, y].Character );
          }
        }
        sb.Append( Util.ToASMData( charData, false, 0, DataByteDirective ) );
        if ( ( Settings.Assembly.MapSizeCommentEnabled ) && ( !string.IsNullOrEmpty( Settings.Assembly.CommentChars ) ) )
        {
          sb.Append( "\t\t\t" + Settings.Assembly.CommentChars + " tile " + i + ", " + tile.Chars.Width + "x" + tile.Chars.Height );
        }
        sb.AppendLine();
      }
      sb.AppendLine();

      sb.AppendLine( LabelPrefix + "TILES_CHAR_TABLE_LOW" + labelSuffix );
      GR.Memory.ByteBuffer tableLow = new GR.Memory.ByteBuffer();
      StringBuilder sbTable = new StringBuilder();
      sbTable.Append( DataByteDirective + " " );
      for ( int i = 0; i < tiles.Count; ++i )
      {
        if ( i > 0 ) sbTable.Append( ", " );
        sbTable.Append( "<" + LabelPrefix + "TILE_CHAR_" + i.ToString( "D2" ) );
      }
      sb.AppendLine( sbTable.ToString() );
      sb.AppendLine();

      sb.AppendLine( LabelPrefix + "TILES_CHAR_TABLE_HIGH" + labelSuffix );
      sbTable = new StringBuilder();
      sbTable.Append( DataByteDirective + " " );
      for ( int i = 0; i < tiles.Count; ++i )
      {
        if ( i > 0 ) sbTable.Append( ", " );
        sbTable.Append( ">" + LabelPrefix + "TILE_CHAR_" + i.ToString( "D2" ) );
      }
      sb.AppendLine( sbTable.ToString() );
      sb.AppendLine();

      sb.AppendLine( LabelPrefix + "TILES_COLOR_DATA" + labelSuffix );
      for ( int i = 0; i < tiles.Count; ++i )
      {
        var tile = tiles[i];
        sb.Append( LabelPrefix + "TILE_COLOR_" + i.ToString( "D2" ) + labelSuffix + " " );

        GR.Memory.ByteBuffer colorData = new GR.Memory.ByteBuffer();
        for ( int y = 0; y < tile.Chars.Height; ++y )
        {
          for ( int x = 0; x < tile.Chars.Width; ++x )
          {
            colorData.AppendU8( tile.Chars[x, y].Color );
          }
        }
        sb.AppendLine( Util.ToASMData( colorData, false, 0, DataByteDirective ) );
      }
      sb.AppendLine();

      sb.AppendLine( LabelPrefix + "TILES_COLOR_TABLE_LOW" + labelSuffix );
      sbTable = new StringBuilder();
      sbTable.Append( DataByteDirective + " " );
      for ( int i = 0; i < tiles.Count; ++i )
      {
        if ( i > 0 ) sbTable.Append( ", " );
        sbTable.Append( "<" + LabelPrefix + "TILE_COLOR_" + i.ToString( "D2" ) );
      }
      sb.AppendLine( sbTable.ToString() );
      sb.AppendLine();

      sb.AppendLine( LabelPrefix + "TILES_COLOR_TABLE_HIGH" + labelSuffix );
      sbTable = new StringBuilder();
      sbTable.Append( DataByteDirective + " " );
      for ( int i = 0; i < tiles.Count; ++i )
      {
        if ( i > 0 ) sbTable.Append( ", " );
        sbTable.Append( ">" + LabelPrefix + "TILE_COLOR_" + i.ToString( "D2" ) );
      }
      sb.AppendLine( sbTable.ToString() );
      sb.AppendLine();


      if ( ( Settings.Assembly.ExportMapAsCharAndColors )
      &&   ( Settings.Assembly.ExportMapColors ) )
      {
        sb.AppendLine( LabelPrefix + "MAPS_COLOR_TABLE_LOW" + labelSuffix );
        sbTable = new StringBuilder();
        sbTable.Append( DataByteDirective + " " );
        for ( int i = 0; i < exportMaps.Count; ++i )
        {
          if ( i > 0 ) sbTable.Append( ", " );
          sbTable.Append( "<" + LabelPrefix + "MAP_" + ( i + 1 ).ToString( "D2" ) + "_COLOR" );
        }
        sb.AppendLine( sbTable.ToString() );
        sb.AppendLine();

        sb.AppendLine( LabelPrefix + "MAPS_COLOR_TABLE_HIGH" + labelSuffix );
        sbTable = new StringBuilder();
        sbTable.Append( DataByteDirective + " " );
        for ( int i = 0; i < exportMaps.Count; ++i )
        {
          if ( i > 0 ) sbTable.Append( ", " );
          sbTable.Append( ">" + LabelPrefix + "MAP_" + ( i + 1 ).ToString( "D2" ) + "_COLOR" );
        }
        sb.AppendLine( sbTable.ToString() );
        sb.AppendLine();
      }

      sb.AppendLine( LabelPrefix + "MAPS_TABLE_LOW" + labelSuffix );
      sbTable = new StringBuilder();
      sbTable.Append( DataByteDirective + " " );
      for ( int i = 0; i < exportMaps.Count; ++i )
      {
        if ( i > 0 ) sbTable.Append( ", " );
        sbTable.Append( "<" + LabelPrefix + "MAP_" + ( i + 1 ).ToString( "D2" ) );
      }
      sb.AppendLine( sbTable.ToString() );
      sb.AppendLine();
      
      sb.AppendLine( LabelPrefix + "MAPS_TABLE_HIGH" + labelSuffix );
      sbTable = new StringBuilder();
      sbTable.Append( DataByteDirective + " " );
      for ( int i = 0; i < exportMaps.Count; ++i )
      {
        if ( i > 0 ) sbTable.Append( ", " );
        sbTable.Append( ">" + LabelPrefix + "MAP_" + ( i + 1 ).ToString( "D2" ) );
      }
      sb.AppendLine( sbTable.ToString() );
      sb.AppendLine();

      if ( Settings.Assembly.ExportPassableBitfields )
      {
        sb.AppendLine( LabelPrefix + "MAPS_PASSABLE_BITS_TABLE_LOW" + labelSuffix );
        sbTable = new StringBuilder();
        sbTable.Append( DataByteDirective + " " );
        for ( int i = 0; i < exportMaps.Count; ++i )
        {
          if ( i > 0 ) sbTable.Append( ", " );
          sbTable.Append( "<" + LabelPrefix + "MAP_" + ( i + 1 ).ToString( "D2" ) + "_PASSABLE_BITS" );
        }
        sb.AppendLine( sbTable.ToString() );
        sb.AppendLine();

        sb.AppendLine( LabelPrefix + "MAPS_PASSABLE_BITS_TABLE_HIGH" + labelSuffix );
        sbTable = new StringBuilder();
        sbTable.Append( DataByteDirective + " " );
        for ( int i = 0; i < exportMaps.Count; ++i )
        {
          if ( i > 0 ) sbTable.Append( ", " );
          sbTable.Append( ">" + LabelPrefix + "MAP_" + ( i + 1 ).ToString( "D2" ) + "_PASSABLE_BITS" );
        }
        sb.AppendLine( sbTable.ToString() );
        sb.AppendLine();
      }

      // Marker Tables
      AppendMarkerGlobalTables( sb, LabelPrefix, DataByteDirective, Settings.Assembly.ExportHex );

      for ( int i = 0; i < exportMaps.Count; ++i )
      {
        var map = exportMaps[i];
        sb.Append( LabelPrefix + "MAP_" + ( i + 1 ).ToString( "D2" ) + labelSuffix + " " );
        if ( (Settings.Assembly.MapSizeCommentEnabled) && (!string.IsNullOrEmpty(Settings.Assembly.CommentChars)) )
        {
          sb.Append( Settings.Assembly.CommentChars + " " + map.Name );
        }
        sb.AppendLine();


        // Collect tiles
        GR.Memory.ByteBuffer mapTiles = new GR.Memory.ByteBuffer();

        if ( Settings.Assembly.ExportMapAsCharAndColors )
        {
          GR.Memory.ByteBuffer mapColorBuffer = new GR.Memory.ByteBuffer();
          int     exportWidth = 0;
          int     exportHeight = 0;
          for ( int y = 0; y < map.Tiles.Height; ++y )
          {
            for ( int x = 0; x < map.Tiles.Width; ++x )
            {
              int tileIndex = GetExportTileIndex( map, map.Tiles[x, y] );
              if ( ( tileIndex >= 0 )
              &&   ( tileIndex < CharsetOf( map ).Tiles.Count ) )
              {
                var tile = CharsetOf( map ).Tiles[tileIndex];
                if ( x * map.TileSpacingX + tile.Chars.Width > exportWidth )
                {
                   exportWidth = x * map.TileSpacingX + tile.Chars.Width;
                }
                if ( y * map.TileSpacingY + tile.Chars.Height > exportHeight )
                {
                   exportHeight = y * map.TileSpacingY + tile.Chars.Height;
                }
              }
            }
          }
          if ( exportWidth == 0 )
          {
             exportWidth = map.Tiles.Width * map.TileSpacingX;
          }
          if ( exportHeight == 0 )
          {
             exportHeight = map.Tiles.Height * map.TileSpacingY;
          }

          mapTiles.Resize( (uint)( exportWidth * exportHeight ) );
          if ( Settings.Assembly.ExportMapColors )
          {
            mapColorBuffer.Resize( (uint)( exportWidth * exportHeight ) );
          }
          for ( int y = 0; y < map.Tiles.Height; ++y )
          {
            for ( int x = 0; x < map.Tiles.Width; ++x )
            {
              int tileIndex = GetExportTileIndex( map, map.Tiles[x, y] );
              if ( ( tileIndex >= 0 )
              &&   ( tileIndex < CharsetOf( map ).Tiles.Count )
              &&   ( tileIndex != Settings.Assembly.EmptyTileIndex ) )
              {
                var tile = CharsetOf( map ).Tiles[tileIndex];
                for ( int ty = 0; ty < tile.Chars.Height; ++ty )
                {
                  for ( int tx = 0; tx < tile.Chars.Width; ++tx )
                  {
                    int finalX = x * map.TileSpacingX + tx;
                    int finalY = y * map.TileSpacingY + ty;

                    if ( ( finalX < exportWidth )
                    &&   ( finalY < exportHeight ) )
                    {
                      int offset = finalX + finalY * exportWidth;

                      mapTiles.SetU8At( offset, tile.Chars[tx, ty].Character );
                      if ( Settings.Assembly.ExportMapColors )
                      {
                        mapColorBuffer.SetU8At( offset, tile.Chars[tx, ty].Color );
                      }
                    }
                  }
                }
              }
            }
          }
          sb.AppendLine( Util.ToASMData( mapTiles, WrapData, WrapByteCount, DataByteDirective ) );

          if ( Settings.Assembly.ExportMapColors )
          {
            sb.Append( LabelPrefix + "MAP_" + ( i + 1 ).ToString( "D2" ) + "_COLOR" + labelSuffix + " " );
            if ( (Settings.Assembly.MapSizeCommentEnabled) && (!string.IsNullOrEmpty(Settings.Assembly.CommentChars)) )
            {
              sb.Append( Settings.Assembly.CommentChars + " " + map.Name );
            }
            sb.AppendLine();
            sb.AppendLine( Util.ToASMData( mapColorBuffer, WrapData, WrapByteCount, DataByteDirective ) );
          }
        }
        else
        {
          // dense
          if ( WrapMapData )
          {
            // like regular export
            for ( int y = 0; y < map.Tiles.Height; ++y )
            {
              for ( int x = 0; x < map.Tiles.Width; ++x )
              {
                mapTiles.AppendU8( (byte)GetExportTileIndex( map, map.Tiles[x, y] ) );
              }
            }
            sb.AppendLine( Util.ToASMData( mapTiles, WrapData, WrapByteCount, DataByteDirective ) );
          }
          else
          {
            // dense
            var mapData = ExportMapAsBuffer( map, !Vertical );

            if ( WrapMapData )
            {
              // like regular export
              sb.AppendLine( Util.ToASMData( mapData, WrapData, WrapByteCount, DataByteDirective ) );
            }
            else
            {
              // one line per row
              // RowByRow = !Vertical
              // if Vertical = false (Horizontal), we want Width bytes per line
              // if Vertical = true (Vertical), we want Height bytes per line
              // ExportMapAsBuffer returns data ordered by the requested direction
              // So we just chop it into linear chunks of the minor dimension stride
              int stride = Vertical ? map.Tiles.Height : map.Tiles.Width;
              int numLines = (int)mapData.Length / stride;
              GR.Memory.ByteBuffer  lineData = new GR.Memory.ByteBuffer();
              for ( int k = 0; k < numLines; ++k )
              {
                lineData.Clear();
                // manually copy bytes to avoid allocating new buffer if possible, but AppendU8 is fast
                for ( int x = 0; x < stride; ++x )
                {
                  lineData.AppendU8( mapData.ByteAt( k * stride + x ) );
                }
                sb.AppendLine( Util.ToASMData( lineData, false, 0, DataByteDirective ) );
              }
            }
          }
        }

        if ( Settings.Assembly.ExportPassableBitfields )
        {
          sb.Append( LabelPrefix );
          sb.AppendLine( "MAP_" + ( i + 1 ).ToString( "D2" ) + "_PASSABLE_BITS" + labelSuffix );

           int passableWidth = map.Tiles.Width * map.TileSpacingX;
           int passableHeight = map.Tiles.Height * map.TileSpacingY;
           for ( int ty = 0; ty < map.Tiles.Height; ++ty )
           {
             for ( int tx = 0; tx < map.Tiles.Width; ++tx )
             {
               int tileIndex = GetExportTileIndex( map, map.Tiles[tx, ty] );
               if ( ( tileIndex >= 0 )
               &&   ( tileIndex < CharsetOf( map ).Tiles.Count ) )
               {
                 var tile = CharsetOf( map ).Tiles[tileIndex];
                 int w = tx * map.TileSpacingX + tile.Chars.Width;
                 int h = ty * map.TileSpacingY + tile.Chars.Height;
                 if ( w > passableWidth )
                 {
                   passableWidth = w;
                 }
                 if ( h > passableHeight )
                 {
                   passableHeight = h;
                 }
               }
             }
           }

           bool[] passable = new bool[passableWidth * passableHeight];
           for ( int idx = 0; idx < passable.Length; ++idx )
           {
             passable[idx] = true;
           }
           for ( int ty = 0; ty < map.Tiles.Height; ++ty )
           {
             for ( int tx = 0; tx < map.Tiles.Width; ++tx )
             {
               int tileIndex = GetExportTileIndex( map, map.Tiles[tx, ty] );
               if ( ( tileIndex >= 0 )
               &&   ( tileIndex < CharsetOf( map ).Tiles.Count )
               &&   ( !CharsetOf( map ).Tiles[tileIndex].Passable ) )
               {
                 var tile = CharsetOf( map ).Tiles[tileIndex];
                 for ( int cy = 0; cy < tile.Chars.Height; ++cy )
                 {
                   for ( int cx = 0; cx < tile.Chars.Width; ++cx )
                   {
                     int px = tx * map.TileSpacingX + cx;
                     int py = ty * map.TileSpacingY + cy;
                     if ( ( px < passableWidth )
                     &&   ( py < passableHeight ) )
                     {
                       passable[py * passableWidth + px] = false;
                     }
                   }
                 }
               }
             }
           }

           // Per-character one-way "blocked" override pass — same as
           // ExportAsAssembly / ExportAsGameBinary. Applied here for
           // parity until this deprecated export path is removed.
           if ( ( map.CharBlockedOverrides.Width  > 0 )
           &&   ( map.CharBlockedOverrides.Height > 0 ) )
           {
             int ovW = System.Math.Min( map.CharBlockedOverrides.Width,  passableWidth );
             int ovH = System.Math.Min( map.CharBlockedOverrides.Height, passableHeight );
             for ( int cy = 0; cy < ovH; ++cy )
             {
               for ( int cx = 0; cx < ovW; ++cx )
               {
                 if ( map.CharBlockedOverrides[cx, cy] )
                 {
                   passable[cy * passableWidth + cx] = false;
                 }
               }
             }
           }

           GR.Memory.ByteBuffer bitfieldData = new GR.Memory.ByteBuffer();
           for ( int y = 0; y < passableHeight; ++y )
           {
             int     currentX = 0;
             while ( currentX < passableWidth )
             {
               byte   bits = 0;
               for ( int bitIndex = 0; bitIndex < 8; ++bitIndex )
               {
                 if ( ( currentX + bitIndex < passableWidth )
                 &&   ( passable[y * passableWidth + currentX + bitIndex] ) )
                 {
                   bits |= (byte)( 1 << ( 7 - bitIndex ) );
                 }
               }
               bitfieldData.AppendU8( bits );
               currentX += 8;
             }
           }
 
           if ( Settings.Assembly.ExportPassableBitfieldsAsBinary )
           {
             int bytesPerLine = WrapData ? WrapByteCount : int.MaxValue;
             int bytesWritten = 0;
             while ( bytesWritten < bitfieldData.Length )
             {
                int bytesToOutput = Math.Min( bytesPerLine, (int)bitfieldData.Length - bytesWritten );
                
                sb.Append( DataByteDirective );
                for ( int k = 0; k < bytesToOutput; ++k )
                {
                  if ( k > 0 ) sb.Append( "," );
                  sb.Append( " %" + Convert.ToString( bitfieldData.ByteAt( bytesWritten + k ), 2 ).PadLeft( 8, '0' ) );
                }
                sb.AppendLine();
                bytesWritten += bytesToOutput;
             }
           }
           else
           {
             sb.AppendLine( Util.ToASMData( bitfieldData, WrapData, WrapByteCount, DataByteDirective ) );
           }
          sb.AppendLine();
        }

        // Markers
        AppendMarkerMapData( sb, map, i, LabelPrefix, DataByteDirective, Settings.Assembly.ExportHex );
      }

      ExportData = sb.ToString();
      return true;
    }


    /// <summary>
    /// THE funnel from a map cell's raw tile index to the index an export
    /// writes. -1 (a flattened empty cell) passes through untouched — callers
    /// gate on >= 0. An index beyond the charset's tile count (a map switched
    /// to a smaller charset) and a NotExportedOnMap tile both become the
    /// project-wide EmptyTileIndex.
    /// </summary>
    public int GetExportTileIndex( MapCharset Charset, int TileIndex )
    {
      if ( TileIndex < 0 )
      {
        return TileIndex;
      }
      if ( ( TileIndex >= Charset.Tiles.Count )
      ||   ( Charset.Tiles[TileIndex].NotExportedOnMap ) )
      {
        return Settings.Assembly.EmptyTileIndex;
      }
      return TileIndex;
    }



    public int GetExportTileIndex( Map map, int TileIndex )
    {
      return GetExportTileIndex( CharsetOf( map ), TileIndex );
    }



    private void AppendMarkerGlobalTables( StringBuilder sb, string LabelPrefix, string DataByteDirective, bool HexFormat )
    {
      if ( !Settings.Assembly.ExportMarkers ) return;

      foreach ( var markerType in MarkerTypes )
      {
        bool isUsed = false;
        foreach ( var map in Maps )
        {
          foreach ( var marker in map.Markers )
          {
            if ( marker.Type == markerType.ID )
            {
              isUsed = true;
              break;
            }
          }
          if ( isUsed ) break;
        }
        if ( !isUsed ) continue;

        sb.Append( LabelPrefix );
        sb.AppendLine( "MAPS_MARKERS_COUNT_" + ( "TAG" + markerType.TagID.ToString( "D3" ) ) );
        
        // Count Table
        StringBuilder sbData = new StringBuilder();
        sbData.Append( DataByteDirective + " " );
        for ( int i = 0; i < Maps.Count; ++i )
        {
          int count = 0;
          foreach ( var marker in Maps[i].Markers )
          {
            if ( marker.Type == markerType.ID )
            {
              ++count;
            }
          }
          if ( i > 0 ) sbData.Append( "," );
          if ( HexFormat )
          {
            sbData.Append( "$" + count.ToString( "X2" ) );
          }
          else
          {
            sbData.Append( count.ToString() );
          }
        }
        sb.AppendLine( sbData.ToString() );

        // Table Low
        sb.AppendLine();
        sb.Append( LabelPrefix );
        sb.AppendLine( "MAPS_MARKERS_TABLE_LOW_" + ( "TAG" + markerType.TagID.ToString( "D3" ) ) );
        sbData = new StringBuilder();
        sbData.Append( DataByteDirective + " " );
        for ( int i = 0; i < Maps.Count; ++i )
        {
          int count = 0;
          foreach ( var marker in Maps[i].Markers )
          {
            if ( marker.Type == markerType.ID )
            {
              ++count;
            }
          }

          if ( i > 0 ) sbData.Append( "," );
          if ( count == 0 )
          {
             if ( HexFormat ) sbData.Append( "$00" );
             else sbData.Append( "0" );
          }
          else
          {
            sbData.Append( "<" + LabelPrefix + "MAP_" + ( i + 1 ).ToString( "D2" ) + "_MARKERS_" + ( "TAG" + markerType.TagID.ToString( "D3" ) ) );
          }
        }
        sb.AppendLine( sbData.ToString() );

        // Table High
        sb.AppendLine();
        sb.Append( LabelPrefix );
        sb.AppendLine( "MAPS_MARKERS_TABLE_HIGH_" + ( "TAG" + markerType.TagID.ToString( "D3" ) ) );
        sbData = new StringBuilder();
        sbData.Append( DataByteDirective + " " );
        for ( int i = 0; i < Maps.Count; ++i )
        {
          int count = 0;
          foreach ( var marker in Maps[i].Markers )
          {
            if ( marker.Type == markerType.ID )
            {
              ++count;
            }
          }

          if ( i > 0 ) sbData.Append( "," );
          if ( count == 0 )
          {
             if ( HexFormat ) sbData.Append( "$00" );
             else sbData.Append( "0" );
          }
          else
          {
            sbData.Append( ">" + LabelPrefix + "MAP_" + ( i + 1 ).ToString( "D2" ) + "_MARKERS_" + ( "TAG" + markerType.TagID.ToString( "D3" ) ) );
          }
        }
        sb.AppendLine( sbData.ToString() );
        sb.AppendLine();
      }
    }

    private void AppendMarkerMapData( StringBuilder sb, Map map, int mapIndex, string LabelPrefix, string DataByteDirective, bool HexFormat )
    {
        if ( !Settings.Assembly.ExportMarkers ) return;

        foreach ( var markerType in MarkerTypes )
        {
          bool isUsedGlobally = false;
          foreach ( var m in Maps )
          {
            foreach ( var marker in m.Markers )
            {
              if ( marker.Type == markerType.ID )
              {
                isUsedGlobally = true;
                break;
              }
            }
            if ( isUsedGlobally ) break;
          }
          if ( !isUsedGlobally ) continue;

          int     countInMap = 0;
          foreach ( var marker in map.Markers )
          {
             if ( marker.Type == markerType.ID )
             {
               ++countInMap;
             }
          }

          if ( countInMap > 0 )
          {
             sb.Append( LabelPrefix );
             sb.AppendLine( "MAP_" + ( mapIndex + 1 ).ToString( "D2" ) + "_MARKERS_" + ( "TAG" + markerType.TagID.ToString( "D3" ) ) );
             
             foreach ( var marker in map.Markers )
             {
               if ( marker.Type == markerType.ID )
               {
                 sb.Append( DataByteDirective + " " );
             if ( HexFormat )
             {
               sb.Append( "$" + marker.X.ToString( "X2" ) );
               sb.Append( ",$" + marker.Y.ToString( "X2" ) );
               sb.Append( ",$" + markerType.TagID.ToString( "X2" ) );
             }
             else
             {
               sb.Append( marker.X.ToString() );
               sb.Append( "," + marker.Y.ToString() );
               sb.Append( "," + markerType.TagID.ToString() );
             }
             sb.AppendLine();
               }
             }
             sb.AppendLine();
          }
        }
    }



    /// <summary>
    /// Build the parent MAP chunk for one <see cref="Map"/>. Used both by the
    /// project-level save loop and by <see cref="CloneMap"/> (which serializes
    /// then deserializes a map to deep-copy it). Lifting this out of the save
    /// loop means new fields only need to be added in one place.
    ///
    /// <paramref name="IncludeRevisions"/> is false when building the chunk
    /// for a snapshot (i.e. inside a MAP_REVISION wrapper); a snapshot's
    /// Revisions list is always empty in memory, but the explicit parameter
    /// makes that contract impossible to break by accident.
    /// </summary>
    public static GR.IO.FileChunk BuildMapChunk( Map map, bool IncludeRevisions )
    {
      GR.IO.FileChunk chunkMap = new GR.IO.FileChunk( FileChunkConstants.MAP );

      GR.IO.FileChunk chunkMapInfo = new GR.IO.FileChunk( FileChunkConstants.MAP_INFO );

      chunkMapInfo.AppendString( map.Name );
      chunkMapInfo.AppendI32( map.TileSpacingX );
      chunkMapInfo.AppendI32( map.TileSpacingY );
      chunkMapInfo.AppendI32( map.AlternativeMultiColor1 + 1 );
      chunkMapInfo.AppendI32( map.AlternativeMultiColor2 + 1 );
      chunkMapInfo.AppendI32( map.AlternativeBackgroundColor + 1 );
      chunkMapInfo.AppendI32( map.AlternativeBGColor4 + 1 );
      chunkMapInfo.AppendI32( (int)map.AlternativeMode + 1 );
      chunkMapInfo.AppendI32( map.SelectedMarkerType );
      chunkMapInfo.AppendI32( map.MarkerDimOpacity );
      // Appended for NextMarkerGroupId — sequential allocator for the
      // marker toolbar's Find-next button. Forward-compat: older readers
      // simply stop after MarkerDimOpacity and leave the default of 1.
      chunkMapInfo.AppendI32( map.NextMarkerGroupId );
      // Appended for OutlineGuid — stable identity for sidecar data (map
      // outline images). Older readers stop before it; readers guard on
      // the remaining length and fall back to "" (= assign lazily).
      chunkMapInfo.AppendString( map.OutlineGuid ?? "" );
      // Appended for SelectedEntityType — the map's persisted entity-type
      // combo choice (sibling of SelectedMarkerType earlier in the fixed
      // sequence; the editor already SetModified()s on change with the
      // stated intent to persist, but the field was never written).
      // Older readers stop before it and keep the default of -1.
      chunkMapInfo.AppendI32( map.SelectedEntityType );
      // Appended for NotExported — the "Map not exported" checkbox. Older
      // readers stop before it and keep the default of false (exported).
      chunkMapInfo.AppendU8( map.NotExported ? (byte)1 : (byte)0 );
      // Appended for CharsetIndex — which of the project's character sets
      // (and tile libraries) this map is painted with. Older readers stop
      // before it and keep the default of 0 (the only charset they know).
      chunkMapInfo.AppendU8( (byte)Math.Max( 0, Math.Min( 255, map.CharsetIndex ) ) );
      // Appended for MapID - the map's number in the per-map export file
      // names and the MAP_ID_* constants. Older readers stop before it;
      // readers guard on the remaining length and keep -1 (= assigned by
      // the post-load pass, see AssignMissingMapIDs).
      chunkMapInfo.AppendI32( map.MapID );
      chunkMap.Append( chunkMapInfo.ToBuffer() );

      GR.IO.FileChunk chunkMapData = new GR.IO.FileChunk( FileChunkConstants.MAP_DATA );
      chunkMapData.AppendI32( map.Tiles.Width );
      chunkMapData.AppendI32( map.Tiles.Height );
      for ( int j = 0; j < map.Tiles.Height; ++j )
      {
        for ( int i = 0; i < map.Tiles.Width; ++i )
        {
          chunkMapData.AppendI32( map.Tiles[i, j] );
        }
      }
      chunkMap.Append( chunkMapData.ToBuffer() );

      // Per-character color override layer. Char-grid sized (Tiles.Width
      // × spacingX, Tiles.Height × spacingY). Saved as a sparse chunk:
      // skip entirely if every char cell is -1, since most maps won't use
      // this feature and there's no point bloating the file. The reader
      // treats an absent chunk as "all default" and pre-resizes the layer
      // in MAP_DATA. The dimensions written here also disambiguate this
      // (char-grid) format from the legacy (tile-grid) format on load.
      int  saveCharW = map.Tiles.Width  * map.TileSpacingX;
      int  saveCharH = map.Tiles.Height * map.TileSpacingY;
      bool anyOverride = false;
      if ( ( map.TileColorOverrides.Width == saveCharW )
      &&   ( map.TileColorOverrides.Height == saveCharH ) )
      {
        for ( int j = 0; j < saveCharH && !anyOverride; ++j )
        {
          for ( int i = 0; i < saveCharW; ++i )
          {
            if ( map.TileColorOverrides[i, j] != -1 )
            {
              anyOverride = true;
              break;
            }
          }
        }
      }
      if ( anyOverride )
      {
        GR.IO.FileChunk chunkOverrides = new GR.IO.FileChunk( FileChunkConstants.MAP_TILE_COLOR_OVERRIDES );
        chunkOverrides.AppendI32( saveCharW );
        chunkOverrides.AppendI32( saveCharH );
        for ( int j = 0; j < saveCharH; ++j )
        {
          for ( int i = 0; i < saveCharW; ++i )
          {
            chunkOverrides.AppendI32( map.TileColorOverrides[i, j] );
          }
        }
        chunkMap.Append( chunkOverrides.ToBuffer() );
      }

      // Per-character one-way "blocked" override layer (mirrors the
      // color-override chunk above, but stored as 1 byte per cell since
      // the value is binary). Sparse: only emitted when at least one
      // cell is true. Skipping the chunk for fully-default maps keeps
      // pre-feature saves byte-identical (no chunk = layer defaults to
      // all false on load, which is the no-override sentinel).
      bool anyBlocked = false;
      if ( ( map.CharBlockedOverrides.Width == saveCharW )
      &&   ( map.CharBlockedOverrides.Height == saveCharH ) )
      {
        for ( int j = 0; j < saveCharH && !anyBlocked; ++j )
        {
          for ( int i = 0; i < saveCharW; ++i )
          {
            if ( map.CharBlockedOverrides[i, j] )
            {
              anyBlocked = true;
              break;
            }
          }
        }
      }
      if ( anyBlocked )
      {
        GR.IO.FileChunk chunkBlocked = new GR.IO.FileChunk( FileChunkConstants.MAP_CHAR_BLOCKED_OVERRIDES );
        chunkBlocked.AppendI32( saveCharW );
        chunkBlocked.AppendI32( saveCharH );
        for ( int j = 0; j < saveCharH; ++j )
        {
          for ( int i = 0; i < saveCharW; ++i )
          {
            chunkBlocked.AppendU8( map.CharBlockedOverrides[i, j] ? (byte)1 : (byte)0 );
          }
        }
        chunkMap.Append( chunkBlocked.ToBuffer() );
      }

      // Editor-only tile layers above the Background. Layers[0] (Background)
      // already ships in MAP_DATA / MAP_TILE_COLOR_OVERRIDES, so only the upper
      // layers go here. Sparse: skip the chunk entirely unless an upper layer
      // has content (a tile != -1 or a colour override != -1). This keeps
      // pre-layer and untouched-layer saves byte-identical — the default empty
      // upper layers are re-synthesized on load.
      bool anyUpperLayerContent = false;
      for ( int li = 1; ( li < map.Layers.Count ) && ( !anyUpperLayerContent ); ++li )
      {
        var ul = map.Layers[li];
        for ( int j = 0; ( j < ul.Tiles.Height ) && ( !anyUpperLayerContent ); ++j )
        {
          for ( int i = 0; i < ul.Tiles.Width; ++i )
          {
            if ( ul.Tiles[i, j] != -1 )
            {
              anyUpperLayerContent = true;
              break;
            }
          }
        }
        for ( int j = 0; ( j < ul.TileColorOverrides.Height ) && ( !anyUpperLayerContent ); ++j )
        {
          for ( int i = 0; i < ul.TileColorOverrides.Width; ++i )
          {
            if ( ul.TileColorOverrides[i, j] != -1 )
            {
              anyUpperLayerContent = true;
              break;
            }
          }
        }
      }
      // Also persist when a layer is hidden or a non-default layer is selected,
      // even with no upper-layer tile content — otherwise that state would be
      // lost on save. A fully-default map (all layers visible, Background
      // selected, no upper content) still skips the chunk and stays byte-identical.
      bool anyLayerHidden = false;
      for ( int li = 0; li < map.Layers.Count; ++li )
      {
        if ( !map.Layers[li].Visible )
        {
          anyLayerHidden = true;
          break;
        }
      }
      if ( anyUpperLayerContent || anyLayerHidden || ( map.SelectedLayerIndex != 0 ) )
      {
        GR.IO.FileChunk chunkLayers = new GR.IO.FileChunk( FileChunkConstants.MAP_LAYERS );
        chunkLayers.AppendI32( map.Layers.Count );
        for ( int li = 1; li < map.Layers.Count; ++li )
        {
          var ul = map.Layers[li];
          chunkLayers.AppendString( ul.Name ?? "" );
          chunkLayers.AppendU8( ul.Visible ? (byte)1 : (byte)0 );
          chunkLayers.AppendI32( ul.Tiles.Width );
          chunkLayers.AppendI32( ul.Tiles.Height );
          for ( int j = 0; j < ul.Tiles.Height; ++j )
          {
            for ( int i = 0; i < ul.Tiles.Width; ++i )
            {
              chunkLayers.AppendI32( ul.Tiles[i, j] );
            }
          }
          // Sparse per-char colour overrides: [count] then count × [x][y][color].
          int cw = ul.TileColorOverrides.Width;
          int ch = ul.TileColorOverrides.Height;
          int overrideCount = 0;
          for ( int j = 0; j < ch; ++j )
          {
            for ( int i = 0; i < cw; ++i )
            {
              if ( ul.TileColorOverrides[i, j] != -1 )
              {
                ++overrideCount;
              }
            }
          }
          chunkLayers.AppendI32( overrideCount );
          for ( int j = 0; j < ch; ++j )
          {
            for ( int i = 0; i < cw; ++i )
            {
              if ( ul.TileColorOverrides[i, j] != -1 )
              {
                chunkLayers.AppendI32( i );
                chunkLayers.AppendI32( j );
                chunkLayers.AppendI32( ul.TileColorOverrides[i, j] );
              }
            }
          }
        }
        // Appended later (position-guarded on read): the per-map selected layer
        // and the Background's own visibility (the per-upper-layer loop above
        // doesn't cover Layers[0], so its Visible isn't otherwise stored).
        chunkLayers.AppendI32( map.SelectedLayerIndex );
        chunkLayers.AppendU8( map.Layers[0].Visible ? (byte)1 : (byte)0 );
        chunkMap.Append( chunkLayers.ToBuffer() );
      }

      if ( map.ExtraDataText.Length > 0 )
      {
        GR.IO.FileChunk chunkMapExtraData = new GR.IO.FileChunk( FileChunkConstants.MAP_EXTRA_DATA_TEXT );

        chunkMapExtraData.AppendString( map.ExtraDataText );

        chunkMap.Append( chunkMapExtraData.ToBuffer() );
      }

      foreach ( var marker in map.Markers )
      {
        GR.IO.FileChunk chunkMarker = new GR.IO.FileChunk( FileChunkConstants.MAP_MARKERS );
        chunkMarker.AppendI32( marker.X );
        chunkMarker.AppendI32( marker.Y );
        chunkMarker.AppendI32( marker.Type );
        chunkMarker.AppendString( marker.Name );
        chunkMarker.AppendU8( marker.Value1 );
        chunkMarker.AppendU8( (byte)( marker.Enabled ? 1 : 0 ) );
        chunkMarker.AppendU8( (byte)( marker.Triggered ? 1 : 0 ) );
        // Appended for Value2 — old files that lack this byte get the default 0.
        chunkMarker.AppendU8( marker.Value2 );
        // Appended for GroupId — same forward-compat pattern, default 0.
        chunkMarker.AppendU8( marker.GroupId );
        // Appended trigger-chain link fields — same pattern, default 0.
        chunkMarker.AppendU8( marker.LinkToID );
        chunkMarker.AppendU8( marker.LinkID );
        // Appended marker footprint — same forward-compat pattern; old files
        // lack these and fall back to a 1x1 marker on read.
        chunkMarker.AppendI32( marker.Width );
        chunkMarker.AppendI32( marker.Height );
        // Appended auto-disable-group flag — same forward-compat pattern,
        // default 0 (firing this marker leaves its group enabled).
        chunkMarker.AppendU8( (byte)( marker.AutoDisableGroupAfterTrigger ? 1 : 0 ) );
        // Appended Value3/Value4 — same forward-compat pattern, default 0 on old files.
        chunkMarker.AppendU8( marker.Value3 );
        chunkMarker.AppendU8( marker.Value4 );
        // Appended editor layer. Always written (like Value3/Value4 before it)
        // so the field has one fixed position; old builds stop reading before
        // it and the chunk's own length skips the extra bytes.
        chunkMarker.AppendI32( marker.LayerIndex );
        chunkMap.Append( chunkMarker.ToBuffer() );
      }

      foreach ( var entity in map.Entities )
      {
        GR.IO.FileChunk chunkEntity = new GR.IO.FileChunk( FileChunkConstants.MAP_ENTITIES );
        chunkEntity.AppendI32( entity.X );
        chunkEntity.AppendI32( entity.Y );
        chunkEntity.AppendI32( entity.Type );
        chunkEntity.AppendU8( entity.Value1 );
        chunkEntity.AppendU8( entity.Value2 );
        chunkEntity.AppendU8( (byte)( entity.Enabled ? 1 : 0 ) );
        // Triggered was added later — old files without this byte get the
        // default false on load (see entity reader for the position check).
        chunkEntity.AppendU8( (byte)( entity.Triggered ? 1 : 0 ) );
        // Appended editor layer - see the marker chunk above for the contract.
        chunkEntity.AppendI32( entity.LayerIndex );
        chunkMap.Append( chunkEntity.ToBuffer() );
      }

      if ( map.ExtraDataOld.Length > 0 )
      {
        GR.IO.FileChunk chunkMapExtraData = new GR.IO.FileChunk( FileChunkConstants.MAP_EXTRA_DATA );

        chunkMapExtraData.AppendU32( map.ExtraDataOld.Length );
        chunkMapExtraData.Append( map.ExtraDataOld );

        chunkMap.Append( chunkMapExtraData.ToBuffer() );
      }

      // Per-map memo (RTF). Only written when non-empty — absent chunk =
      // empty memo, fully back-compat.
      if ( !string.IsNullOrEmpty( map.MemoRTF ) )
      {
        var chunkMemo = new GR.IO.FileChunk( FileChunkConstants.MAP_MEMO );
        chunkMemo.AppendString( map.MemoRTF );
        chunkMap.Append( chunkMemo.ToBuffer() );
      }

      // Revisions live alongside the rest of the map's content. Each
      // MAP_REVISION sub-chunk carries a label, a creation timestamp, and
      // a fully-serialized inner MAP chunk for the snapshot itself. We
      // recurse with IncludeRevisions=false so a snapshot never carries
      // its own revisions (which would be unbounded on save).
      if ( IncludeRevisions )
      {
        foreach ( var revision in map.Revisions )
        {
          if ( revision == null || revision.Snapshot == null ) continue;

          GR.IO.FileChunk chunkRev = new GR.IO.FileChunk( FileChunkConstants.MAP_REVISION );
          chunkRev.AppendString( revision.Name ?? "" );
          // Ticks serialized as a string (no AppendI64 available) — culture-
          // invariant so a project file written on one machine round-trips
          // on another with a different locale.
          chunkRev.AppendString( revision.CreatedAt.Ticks.ToString(
                                   System.Globalization.CultureInfo.InvariantCulture ) );
          chunkRev.Append( BuildMapChunk( revision.Snapshot, false ).ToBuffer() );
          chunkMap.Append( chunkRev.ToBuffer() );
        }
      }

      return chunkMap;
    }



    /// <summary>
    /// Inverse of <see cref="BuildMapChunk"/>: walks the body of a parent
    /// MAP chunk and populates <paramref name="map"/> from its sub-chunks.
    /// </summary>
    public static void ReadMapFromBody( GR.IO.MemoryReader bodyReader, Map map )
    {
      GR.IO.FileChunk mapChunk = new GR.IO.FileChunk();

      while ( mapChunk.ReadFromStream( bodyReader ) )
      {
        GR.IO.MemoryReader mapChunkReader = mapChunk.MemoryReader();
        switch ( mapChunk.Type )
        {
          case FileChunkConstants.MAP_INFO:
            map.Name = mapChunkReader.ReadString();
            map.TileSpacingX = mapChunkReader.ReadInt32();
            map.TileSpacingY = mapChunkReader.ReadInt32();
            map.AlternativeMultiColor1 = mapChunkReader.ReadInt32() - 1;
            map.AlternativeMultiColor2 = mapChunkReader.ReadInt32() - 1;
            map.AlternativeBackgroundColor = mapChunkReader.ReadInt32() - 1;
            map.AlternativeBGColor4 = mapChunkReader.ReadInt32() - 1;
            map.AlternativeMode = (TextCharMode)( mapChunkReader.ReadInt32() - 1 );
            if ( mapChunkReader.Size - mapChunkReader.Position >= 4 )
            {
              map.SelectedMarkerType = mapChunkReader.ReadInt32();
            }
            if ( mapChunkReader.Size - mapChunkReader.Position >= 4 )
            {
              map.MarkerDimOpacity = mapChunkReader.ReadInt32();
            }
            if ( mapChunkReader.Size - mapChunkReader.Position >= 4 )
            {
              map.NextMarkerGroupId = mapChunkReader.ReadInt32();
              if ( map.NextMarkerGroupId < 1 ) map.NextMarkerGroupId = 1;
            }
            if ( mapChunkReader.Size - mapChunkReader.Position >= 4 )
            {
              map.OutlineGuid = mapChunkReader.ReadString();
            }
            if ( mapChunkReader.Size - mapChunkReader.Position >= 4 )
            {
              // Stale IDs (entity type deleted since) are benign — the
              // editor's combo restore leaves nothing selected for an
              // unknown ID.
              map.SelectedEntityType = mapChunkReader.ReadInt32();
            }
            if ( mapChunkReader.Size - mapChunkReader.Position >= 1 )
            {
              map.NotExported = ( mapChunkReader.ReadUInt8() != 0 );
            }
            if ( mapChunkReader.Size - mapChunkReader.Position >= 1 )
            {
              map.CharsetIndex = mapChunkReader.ReadUInt8();
            }
            if ( mapChunkReader.Size - mapChunkReader.Position >= 4 )
            {
              // Out of range (a damaged file) reads as "no ID yet": the
              // post-load pass hands out a free one.
              int mapID = mapChunkReader.ReadInt32();
              map.MapID = ( ( mapID >= 0 ) && ( mapID <= 255 ) ) ? mapID : -1;
            }
            break;
          case FileChunkConstants.MAP_DATA:
            {
              int w = mapChunkReader.ReadInt32();
              int h = mapChunkReader.ReadInt32();

              map.Tiles.Resize( w, h );
              // Char-grid override layer: one slot per character cell on
              // the map (Tiles × spacing). Default to -1 (no override) for
              // every char — the optional MAP_TILE_COLOR_OVERRIDES chunk
              // below may overwrite these. By the time this case runs,
              // MAP_INFO has already set TileSpacingX/Y (it precedes
              // MAP_DATA in the saved chunk order).
              int charW = w * map.TileSpacingX;
              int charH = h * map.TileSpacingY;
              map.TileColorOverrides.Resize( charW, charH );
              for ( int yy = 0; yy < charH; ++yy )
              {
                for ( int xx = 0; xx < charW; ++xx )
                {
                  map.TileColorOverrides[xx, yy] = -1;
                }
              }
              // Per-character "blocked" override layer — same shape as
              // TileColorOverrides above. Resize alone is enough: the
              // default false IS the no-override sentinel, no explicit
              // reset needed. The optional MAP_CHAR_BLOCKED_OVERRIDES
              // chunk below may overwrite individual cells; absent chunk
              // means "no overrides anywhere", which matches every
              // pre-feature project.
              map.CharBlockedOverrides.Resize( charW, charH );

              // Optimization: read entire block at once
              GR.Memory.ByteBuffer  inputBuffer = new GR.Memory.ByteBuffer();
              mapChunkReader.ReadBlock( inputBuffer, (uint)( w * h * 4 ) );

              for ( int j = 0; j < h; ++j )
              {
                for ( int i = 0; i < w; ++i )
                {
                  int offset = ( i + j * w ) * 4;
                  map.Tiles[i, j] = (int)( inputBuffer.ByteAt( offset )
                                       | ( inputBuffer.ByteAt( offset + 1 ) << 8 )
                                       | ( inputBuffer.ByteAt( offset + 2 ) << 16 )
                                       | ( inputBuffer.ByteAt( offset + 3 ) << 24 ) );
                }
              }
            }
            break;
          case FileChunkConstants.MAP_TILE_COLOR_OVERRIDES:
            {
              int chunkW = mapChunkReader.ReadInt32();
              int chunkH = mapChunkReader.ReadInt32();

              int tileW = map.Tiles.Width;
              int tileH = map.Tiles.Height;
              int charW = tileW * map.TileSpacingX;
              int charH = tileH * map.TileSpacingY;

              if ( ( map.TileColorOverrides.Width != charW )
              ||   ( map.TileColorOverrides.Height != charH ) )
              {
                map.TileColorOverrides.Resize( charW, charH );
              }

              if ( ( chunkW == charW )
              &&   ( chunkH == charH ) )
              {
                // New (char-grid) format — read each char's override directly.
                for ( int j = 0; j < charH; ++j )
                {
                  for ( int i = 0; i < charW; ++i )
                  {
                    map.TileColorOverrides[i, j] = mapChunkReader.ReadInt32();
                  }
                }
              }
              else if ( ( chunkW == tileW )
              &&        ( chunkH == tileH ) )
              {
                // Legacy (tile-grid) format from before per-char overrides.
                // Read each tile's value and replicate it across the
                // spacingX × spacingY char block belonging to that tile —
                // visually identical to the old behaviour (the whole tile
                // had one colour) but now stored in the new layout.
                for ( int ty = 0; ty < tileH; ++ty )
                {
                  for ( int tx = 0; tx < tileW; ++tx )
                  {
                    int v = mapChunkReader.ReadInt32();
                    for ( int dy = 0; dy < map.TileSpacingY; ++dy )
                    {
                      for ( int dx = 0; dx < map.TileSpacingX; ++dx )
                      {
                        int cx = tx * map.TileSpacingX + dx;
                        int cy = ty * map.TileSpacingY + dy;
                        if ( ( cx < charW )
                        &&   ( cy < charH ) )
                        {
                          map.TileColorOverrides[cx, cy] = v;
                        }
                      }
                    }
                  }
                }
              }
              else
              {
                // Unknown shape — read defensively, copy what fits.
                // Shouldn't trigger for files written by our save code.
                for ( int j = 0; j < chunkH; ++j )
                {
                  for ( int i = 0; i < chunkW; ++i )
                  {
                    int v = mapChunkReader.ReadInt32();
                    if ( ( i < charW )
                    &&   ( j < charH ) )
                    {
                      map.TileColorOverrides[i, j] = v;
                    }
                  }
                }
              }
            }
            break;
          case FileChunkConstants.MAP_CHAR_BLOCKED_OVERRIDES:
            {
              // Per-character "blocked" override layer. Stored as 1 byte
              // per cell (0 / 1) in char-grid shape. MAP_DATA already
              // resized the layer to the current char-grid; mismatched
              // dimensions here are defensive (clamp on read).
              int chunkW = mapChunkReader.ReadInt32();
              int chunkH = mapChunkReader.ReadInt32();
              int charW  = map.Tiles.Width  * map.TileSpacingX;
              int charH  = map.Tiles.Height * map.TileSpacingY;

              if ( ( map.CharBlockedOverrides.Width != charW )
              ||   ( map.CharBlockedOverrides.Height != charH ) )
              {
                map.CharBlockedOverrides.Resize( charW, charH );
              }

              for ( int j = 0; j < chunkH; ++j )
              {
                for ( int i = 0; i < chunkW; ++i )
                {
                  byte v = mapChunkReader.ReadUInt8();
                  if ( ( i < charW )
                  &&   ( j < charH ) )
                  {
                    map.CharBlockedOverrides[i, j] = ( v != 0 );
                  }
                }
              }
            }
            break;
          case FileChunkConstants.MAP_LAYERS:
            {
              // Editor-only upper tile layers (Layers[1..N-1]). Layers[0]
              // (Background) was already populated by MAP_DATA /
              // MAP_TILE_COLOR_OVERRIDES, which precede this chunk in save
              // order. Replace any pre-seeded upper layers (keep Background).
              int layerCount = mapChunkReader.ReadInt32();
              while ( map.Layers.Count > 1 )
              {
                map.Layers.RemoveAt( map.Layers.Count - 1 );
              }
              for ( int li = 1; li < layerCount; ++li )
              {
                var layer = new MapLayer();
                layer.Name    = mapChunkReader.ReadString();
                layer.Visible = ( mapChunkReader.ReadUInt8() != 0 );
                int w = mapChunkReader.ReadInt32();
                int h = mapChunkReader.ReadInt32();
                layer.Tiles.Resize( w, h );
                for ( int j = 0; j < h; ++j )
                {
                  for ( int i = 0; i < w; ++i )
                  {
                    layer.Tiles[i, j] = mapChunkReader.ReadInt32();
                  }
                }
                // Per-char colour overrides: char-grid sized, default -1, then
                // sparse [count] × [x][y][color] records.
                int charW = w * map.TileSpacingX;
                int charH = h * map.TileSpacingY;
                layer.TileColorOverrides.Resize( charW, charH );
                for ( int j = 0; j < charH; ++j )
                {
                  for ( int i = 0; i < charW; ++i )
                  {
                    layer.TileColorOverrides[i, j] = -1;
                  }
                }
                int overrideCount = mapChunkReader.ReadInt32();
                for ( int o = 0; o < overrideCount; ++o )
                {
                  int ox = mapChunkReader.ReadInt32();
                  int oy = mapChunkReader.ReadInt32();
                  int oc = mapChunkReader.ReadInt32();
                  if ( ( ox >= 0 ) && ( oy >= 0 ) && ( ox < charW ) && ( oy < charH ) )
                  {
                    layer.TileColorOverrides[ox, oy] = oc;
                  }
                }
                map.Layers.Add( layer );
              }
              // Appended later: the per-map selected layer + Background
              // visibility (position-guarded so files saved before these were
              // added fall through to the defaults: layer 0 selected, visible).
              if ( mapChunkReader.Size - mapChunkReader.Position >= 4 )
              {
                map.SelectedLayerIndex = mapChunkReader.ReadInt32();
              }
              if ( mapChunkReader.Size - mapChunkReader.Position >= 1 )
              {
                map.Layers[0].Visible = ( mapChunkReader.ReadUInt8() != 0 );
              }
            }
            break;
          case FileChunkConstants.MAP_EXTRA_DATA:
            {
              uint len = mapChunkReader.ReadUInt32();

              mapChunkReader.ReadBlock( map.ExtraDataOld, len );

              map.ExtraDataText = map.ExtraDataOld.ToString();
              map.ExtraDataOld.Clear();
            }
            break;
          case FileChunkConstants.MAP_MEMO:
            map.MemoRTF = mapChunkReader.ReadString();
            break;
          case FileChunkConstants.MAP_EXTRA_DATA_TEXT:
            {
              map.ExtraDataText = mapChunkReader.ReadString();
            }
            break;
          case FileChunkConstants.MAP_MARKERS:
            {
              Marker  marker = new Marker();
              marker.X = mapChunkReader.ReadInt32();
              marker.Y = mapChunkReader.ReadInt32();
              marker.Type = mapChunkReader.ReadInt32();
              marker.Name = mapChunkReader.ReadString();
              if ( mapChunkReader.Size - mapChunkReader.Position >= 1 )
              {
                marker.Value1 = mapChunkReader.ReadUInt8();
              }
              else
              {
                marker.Value1 = 0;
              }
              if ( mapChunkReader.Size - mapChunkReader.Position >= 1 )
              {
                marker.Enabled = ( mapChunkReader.ReadUInt8() != 0 );
              }
              else
              {
                marker.Enabled = true;
              }
              if ( mapChunkReader.Size - mapChunkReader.Position >= 1 )
              {
                marker.Triggered = ( mapChunkReader.ReadUInt8() != 0 );
              }
              else
              {
                marker.Triggered = false;
              }
              if ( mapChunkReader.Size - mapChunkReader.Position >= 1 )
              {
                marker.Value2 = mapChunkReader.ReadUInt8();
              }
              else
              {
                marker.Value2 = 0;
              }
              if ( mapChunkReader.Size - mapChunkReader.Position >= 1 )
              {
                marker.GroupId = mapChunkReader.ReadUInt8();
              }
              else
              {
                marker.GroupId = 0;
              }
              if ( mapChunkReader.Size - mapChunkReader.Position >= 1 )
              {
                marker.LinkToID = mapChunkReader.ReadUInt8();
              }
              else
              {
                marker.LinkToID = 0;
              }
              if ( mapChunkReader.Size - mapChunkReader.Position >= 1 )
              {
                marker.LinkID = mapChunkReader.ReadUInt8();
              }
              else
              {
                marker.LinkID = 0;
              }
              // Appended marker footprint (Width, Height as I32). Old files
              // stop before these — fall back to a 1x1 marker. Clamp to >= 1
              // so a corrupt file can't produce a zero-size marker.
              if ( mapChunkReader.Size - mapChunkReader.Position >= 4 )
              {
                marker.Width = mapChunkReader.ReadInt32();
                if ( marker.Width < 1 ) marker.Width = 1;
              }
              else
              {
                marker.Width = 1;
              }
              if ( mapChunkReader.Size - mapChunkReader.Position >= 4 )
              {
                marker.Height = mapChunkReader.ReadInt32();
                if ( marker.Height < 1 ) marker.Height = 1;
              }
              else
              {
                marker.Height = 1;
              }
              // Appended auto-disable-group flag. Old files stop before this
              // byte — default false (firing leaves the group enabled).
              if ( mapChunkReader.Size - mapChunkReader.Position >= 1 )
              {
                marker.AutoDisableGroupAfterTrigger = ( mapChunkReader.ReadUInt8() != 0 );
              }
              else
              {
                marker.AutoDisableGroupAfterTrigger = false;
              }
              // Appended Value3. Old files stop before this byte — default 0.
              if ( mapChunkReader.Size - mapChunkReader.Position >= 1 )
              {
                marker.Value3 = mapChunkReader.ReadUInt8();
              }
              else
              {
                marker.Value3 = 0;
              }
              // Appended Value4. Old files stop before this byte — default 0.
              if ( mapChunkReader.Size - mapChunkReader.Position >= 1 )
              {
                marker.Value4 = mapChunkReader.ReadUInt8();
              }
              else
              {
                marker.Value4 = 0;
              }
              // Appended editor layer. Old files stop before it — default 0
              // (Background). NOT clamped here: the MAP_LAYERS chunk may not
              // have been read yet, so Layers.Count is not final until the
              // post-load pass below.
              if ( mapChunkReader.Size - mapChunkReader.Position >= 4 )
              {
                marker.LayerIndex = mapChunkReader.ReadInt32();
              }
              else
              {
                marker.LayerIndex = 0;
              }
              map.Markers.Add( marker );
            }
            break;
          case FileChunkConstants.MAP_ENTITIES:
            {
              Entity  entity = new Entity();
              entity.X = mapChunkReader.ReadInt32();
              entity.Y = mapChunkReader.ReadInt32();
              entity.Type = mapChunkReader.ReadInt32();
              if ( mapChunkReader.Size - mapChunkReader.Position >= 1 )
              {
                entity.Value1 = mapChunkReader.ReadUInt8();
              }
              if ( mapChunkReader.Size - mapChunkReader.Position >= 1 )
              {
                entity.Value2 = mapChunkReader.ReadUInt8();
              }
              if ( mapChunkReader.Size - mapChunkReader.Position >= 1 )
              {
                entity.Enabled = ( mapChunkReader.ReadUInt8() != 0 );
              }
              else
              {
                entity.Enabled = true;
              }
              if ( mapChunkReader.Size - mapChunkReader.Position >= 1 )
              {
                entity.Triggered = ( mapChunkReader.ReadUInt8() != 0 );
              }
              else
              {
                entity.Triggered = false;
              }
              // Appended editor layer — see the marker chunk above.
              if ( mapChunkReader.Size - mapChunkReader.Position >= 4 )
              {
                entity.LayerIndex = mapChunkReader.ReadInt32();
              }
              else
              {
                entity.LayerIndex = 0;
              }
              map.Entities.Add( entity );
            }
            break;
          case FileChunkConstants.MAP_REVISION:
            {
              // The revision wrapper carries label + timestamp, then a
              // fully-formed inner MAP chunk for the snapshot itself.
              var revision = new MapRevision();
              revision.Name = mapChunkReader.ReadString();
              string ticksText = mapChunkReader.ReadString();
              long ticks = 0;
              long.TryParse( ticksText,
                             System.Globalization.NumberStyles.Integer,
                             System.Globalization.CultureInfo.InvariantCulture,
                             out ticks );
              if ( ticks <= 0 ) ticks = DateTime.Now.Ticks;
              revision.CreatedAt = new DateTime( ticks );

              // Find the inner MAP chunk and walk its body.
              GR.IO.FileChunk innerMapChunk = new GR.IO.FileChunk();
              if ( innerMapChunk.ReadFromStream( mapChunkReader )
              &&   innerMapChunk.Type == FileChunkConstants.MAP )
              {
                var snapshot = new Map();
                ReadMapFromBody( innerMapChunk.MemoryReader(), snapshot );
                revision.Snapshot = snapshot;
                map.Revisions.Add( revision );
              }
            }
            break;
        }
      }
      // Pre-layer files (and revision snapshots / clones) carry no MAP_LAYERS
      // chunk — synthesize the default Background + the empty upper layers.
      // No-op when the chunk already supplied DEFAULT_LAYER_COUNT layers. Empty
      // upper layers are not written on save, so this keeps pre-layer files
      // byte-identical.
      map.EnsureDefaultLayers();
      // Clamp the persisted selected layer to the (now-guaranteed) layer range.
      if ( map.SelectedLayerIndex < 0 )
      {
        map.SelectedLayerIndex = 0;
      }
      else if ( map.SelectedLayerIndex >= map.Layers.Count )
      {
        map.SelectedLayerIndex = map.Layers.Count - 1;
      }
      // Marker / entity layers, clamped HERE and not at chunk-read time: the
      // MAP_MARKERS and MAP_ENTITIES chunks can precede MAP_LAYERS in the body,
      // so Layers.Count only becomes final after EnsureDefaultLayers above. A
      // file written by a build with more layers (or a damaged one) drops its
      // out-of-range markers onto the topmost layer that exists rather than
      // making them invisible.
      int topLayer = map.Layers.Count - 1;
      foreach ( var marker in map.Markers )
      {
        if ( marker.LayerIndex < 0 ) marker.LayerIndex = 0;
        else if ( marker.LayerIndex > topLayer ) marker.LayerIndex = topLayer;
      }
      foreach ( var entity in map.Entities )
      {
        if ( entity.LayerIndex < 0 ) entity.LayerIndex = 0;
        else if ( entity.LayerIndex > topLayer ) entity.LayerIndex = topLayer;
      }
    }



    /// <summary>
    /// Deep-copy a <see cref="Map"/> by round-tripping it through the chunk
    /// serializer. Robust by construction: any future field added to the
    /// serializer is automatically copied. The clone has an empty
    /// <see cref="Map.Revisions"/> list (we never want history nested inside
    /// another snapshot).
    /// </summary>
    public static Map CloneMap( Map source )
    {
      if ( source == null ) return null;

      var bytes = BuildMapChunk( source, IncludeRevisions: false ).ToBuffer();

      var memReader = new GR.IO.MemoryReader( bytes );
      var outerChunk = new GR.IO.FileChunk();
      var clone = new Map();
      if ( outerChunk.ReadFromStream( memReader )
      &&   outerChunk.Type == FileChunkConstants.MAP )
      {
        ReadMapFromBody( outerChunk.MemoryReader(), clone );
      }
      return clone;
    }

  }
}
