using System;
using System.Collections.Generic;
using System.Windows.Forms;



namespace RetroDevStudio.Dialogs
{
  /// <summary>
  /// Asked by the map editor's marker navigation arrows when several markers
  /// qualify as the place to go (several markers link to the selected one, or
  /// several share the ID it links to): one row per candidate, the user picks
  /// the marker to go to or cancels. Purely a picker - it changes nothing.
  /// </summary>
  public partial class DlgChooseMarker : Form
  {
    /// <summary>Index of the picked row in the list handed to the constructor, -1 when cancelled.</summary>
    public int ChosenIndex
    {
      get;
      private set;
    }



    /// <summary>
    /// Rows holds one entry per candidate, each with one text per list column
    /// (ID, Type, Position, Layer, Values), in the order the caller wants them
    /// shown.
    /// </summary>
    public DlgChooseMarker( StudioCore Core, string Headline, List<string[]> Rows )
    {
      ChosenIndex = -1;

      InitializeComponent();

      labelHeadline.Text = Headline;
      // The handle exists before the rows go in, so they are added natively
      // right here instead of being buffered and replayed at Show time.
      if ( !listMarkers.IsHandleCreated )
      {
        _ = listMarkers.Handle;
      }
      foreach ( var row in Rows )
      {
        listMarkers.Items.Add( new ListViewItem( row ) );
      }
      if ( listMarkers.Items.Count > 0 )
      {
        listMarkers.Items[0].Selected = true;
        listMarkers.Items[0].Focused = true;
      }
      btnGoTo.Enabled = ( listMarkers.SelectedIndices.Count > 0 );
      // The list has the focus: arrow keys pick, Enter goes, Esc cancels.
      ActiveControl = listMarkers;

      Core.Theming.ApplyTheme( this );
    }



    private void listMarkers_SelectedIndexChanged( object sender, EventArgs e )
    {
      btnGoTo.Enabled = ( listMarkers.SelectedIndices.Count > 0 );
    }



    private void listMarkers_DoubleClick( object sender, EventArgs e )
    {
      ChooseSelectedRowAndClose();
    }



    private void btnGoTo_Click( DecentForms.ControlBase Sender )
    {
      ChooseSelectedRowAndClose();
    }



    private void btnCancel_Click( DecentForms.ControlBase Sender )
    {
      ChosenIndex = -1;
      DialogResult = DialogResult.Cancel;
      Close();
    }



    private void ChooseSelectedRowAndClose()
    {
      if ( listMarkers.SelectedIndices.Count == 0 )
      {
        return;
      }
      ChosenIndex = listMarkers.SelectedIndices[0];
      DialogResult = DialogResult.OK;
      Close();
    }



  }
}
