namespace RetroDevStudio.Dialogs
{
  partial class DlgChooseMarker
  {
    /// <summary>Required designer variable.</summary>
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose( bool disposing )
    {
      if ( disposing && ( components != null ) )
      {
        components.Dispose();
      }
      base.Dispose( disposing );
    }

    #region Windows Form Designer generated code

    private void InitializeComponent()
    {
      labelHeadline = new System.Windows.Forms.Label();
      listMarkers = new System.Windows.Forms.ListView();
      columnMarkerID = new System.Windows.Forms.ColumnHeader();
      columnMarkerType = new System.Windows.Forms.ColumnHeader();
      columnMarkerPosition = new System.Windows.Forms.ColumnHeader();
      columnMarkerLayer = new System.Windows.Forms.ColumnHeader();
      columnMarkerValues = new System.Windows.Forms.ColumnHeader();
      btnGoTo = new DecentForms.Button();
      btnCancel = new DecentForms.Button();
      SuspendLayout();
      //
      // labelHeadline
      //
      labelHeadline.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
      labelHeadline.Location = new System.Drawing.Point( 12, 9 );
      labelHeadline.Name = "labelHeadline";
      labelHeadline.Size = new System.Drawing.Size( 536, 30 );
      labelHeadline.TabIndex = 3;
      labelHeadline.Text = "Several markers qualify. Which one do you want to go to?";
      //
      // listMarkers
      //
      listMarkers.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
      listMarkers.Columns.AddRange( new System.Windows.Forms.ColumnHeader[] { columnMarkerID, columnMarkerType, columnMarkerPosition, columnMarkerLayer, columnMarkerValues } );
      listMarkers.FullRowSelect = true;
      listMarkers.HeaderStyle = System.Windows.Forms.ColumnHeaderStyle.Nonclickable;
      listMarkers.HideSelection = false;
      listMarkers.Location = new System.Drawing.Point( 12, 42 );
      listMarkers.MultiSelect = false;
      listMarkers.Name = "listMarkers";
      listMarkers.Size = new System.Drawing.Size( 536, 205 );
      listMarkers.TabIndex = 0;
      listMarkers.UseCompatibleStateImageBehavior = false;
      listMarkers.View = System.Windows.Forms.View.Details;
      listMarkers.SelectedIndexChanged += listMarkers_SelectedIndexChanged;
      listMarkers.DoubleClick += listMarkers_DoubleClick;
      //
      // columnMarkerID
      //
      columnMarkerID.Text = "ID";
      columnMarkerID.Width = 40;
      //
      // columnMarkerType
      //
      columnMarkerType.Text = "Type";
      columnMarkerType.Width = 170;
      //
      // columnMarkerPosition
      //
      columnMarkerPosition.Text = "Position";
      columnMarkerPosition.Width = 80;
      //
      // columnMarkerLayer
      //
      columnMarkerLayer.Text = "Layer";
      columnMarkerLayer.Width = 110;
      //
      // columnMarkerValues
      //
      columnMarkerValues.Text = "Values 1-4";
      columnMarkerValues.Width = 110;
      //
      // btnGoTo
      //
      btnGoTo.AccessibleRole = System.Windows.Forms.AccessibleRole.PushButton;
      btnGoTo.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right;
      btnGoTo.BorderStyle = DecentForms.BorderStyle.FLAT;
      btnGoTo.ButtonBorder = DecentForms.Button.ButtonStyle.RAISED;
      btnGoTo.DialogResult = System.Windows.Forms.DialogResult.OK;
      btnGoTo.Image = null;
      btnGoTo.Location = new System.Drawing.Point( 360, 262 );
      btnGoTo.Name = "btnGoTo";
      btnGoTo.Size = new System.Drawing.Size( 100, 23 );
      btnGoTo.TabIndex = 1;
      btnGoTo.Text = "Go to marker";
      btnGoTo.Click += btnGoTo_Click;
      //
      // btnCancel
      //
      btnCancel.AccessibleRole = System.Windows.Forms.AccessibleRole.PushButton;
      btnCancel.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right;
      btnCancel.BorderStyle = DecentForms.BorderStyle.FLAT;
      btnCancel.ButtonBorder = DecentForms.Button.ButtonStyle.RAISED;
      btnCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
      btnCancel.Image = null;
      btnCancel.Location = new System.Drawing.Point( 468, 262 );
      btnCancel.Name = "btnCancel";
      btnCancel.Size = new System.Drawing.Size( 80, 23 );
      btnCancel.TabIndex = 2;
      btnCancel.Text = "Cancel";
      btnCancel.Click += btnCancel_Click;
      //
      // DlgChooseMarker
      //
      AcceptButton = btnGoTo;
      AutoScaleDimensions = new System.Drawing.SizeF( 6F, 13F );
      AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
      CancelButton = btnCancel;
      ClientSize = new System.Drawing.Size( 560, 297 );
      Controls.Add( listMarkers );
      Controls.Add( btnGoTo );
      Controls.Add( btnCancel );
      Controls.Add( labelHeadline );
      FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
      MaximizeBox = false;
      MinimizeBox = false;
      Name = "DlgChooseMarker";
      Padding = new System.Windows.Forms.Padding( 9 );
      ShowIcon = false;
      ShowInTaskbar = false;
      StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
      Text = "Go to marker";
      ResumeLayout( false );
    }

    #endregion

    private System.Windows.Forms.Label labelHeadline;
    private System.Windows.Forms.ListView listMarkers;
    private System.Windows.Forms.ColumnHeader columnMarkerID;
    private System.Windows.Forms.ColumnHeader columnMarkerType;
    private System.Windows.Forms.ColumnHeader columnMarkerPosition;
    private System.Windows.Forms.ColumnHeader columnMarkerLayer;
    private System.Windows.Forms.ColumnHeader columnMarkerValues;
    private DecentForms.Button btnGoTo;
    private DecentForms.Button btnCancel;
  }
}
