using System;
using System.Collections.Generic;
using System.ComponentModel;
using RetroDevStudio.Formats;



namespace RetroDevStudio.Documents
{
  /// <summary>
  /// What the Entities tab's property grid edits: one entity type's archetype
  /// property values, one row per MapProject.EntityProperty in schema order
  /// (a BOOL as True/False, a BYTE as 0..255, a WORD as 0..65535). Reads and
  /// writes go straight to the type through MapProject.EntityPropertyValueOf
  /// and SetEntityPropertyValue; a write that changes the value calls Changed
  /// (the editor marks the document modified). A value shows bold when it
  /// differs from the default 0 / false, and resets to that default.
  /// Assigning a bag to the grid reads only - nothing is written back until
  /// the user edits a row.
  /// </summary>
  public class EntityTypePropertyBag : ICustomTypeDescriptor
  {
    public readonly MapProject            Project;
    public readonly MapProject.EntityType Type;
    private readonly Action               m_Changed;



    public EntityTypePropertyBag( MapProject Project, MapProject.EntityType Type, Action Changed )
    {
      this.Project = Project;
      this.Type    = Type;
      m_Changed    = Changed;
    }



    internal void RaiseChanged()
    {
      if ( m_Changed != null )
      {
        m_Changed();
      }
    }



    /// <summary>One descriptor per archetype property, in schema order.</summary>
    public PropertyDescriptorCollection GetProperties()
    {
      var descriptors = new List<PropertyDescriptor>();
      if ( Project != null )
      {
        foreach ( var property in Project.EntityProperties )
        {
          descriptors.Add( new EntityPropertyDescriptor( this, property ) );
        }
      }
      return new PropertyDescriptorCollection( descriptors.ToArray(), true );
    }



    public PropertyDescriptorCollection GetProperties( Attribute[] Attributes )
    {
      return GetProperties();
    }



    public AttributeCollection GetAttributes()
    {
      return AttributeCollection.Empty;
    }



    public string GetClassName()
    {
      return "Entity type";
    }



    public string GetComponentName()
    {
      return ( Type != null ) ? Type.Name : "";
    }



    public TypeConverter GetConverter()
    {
      return null;
    }



    public EventDescriptor GetDefaultEvent()
    {
      return null;
    }



    public PropertyDescriptor GetDefaultProperty()
    {
      return null;
    }



    public object GetEditor( Type EditorBaseType )
    {
      return null;
    }



    public EventDescriptorCollection GetEvents()
    {
      return EventDescriptorCollection.Empty;
    }



    public EventDescriptorCollection GetEvents( Attribute[] Attributes )
    {
      return EventDescriptorCollection.Empty;
    }



    public object GetPropertyOwner( PropertyDescriptor Descriptor )
    {
      return this;
    }
  }



  /// <summary>
  /// One archetype property of an EntityTypePropertyBag. Its grid name is
  /// unique per property ID (two properties may share a display name); the
  /// row shows the property's name and its Description in the help pane.
  /// </summary>
  public class EntityPropertyDescriptor : PropertyDescriptor
  {
    public readonly MapProject.EntityProperty Property;
    private readonly EntityTypePropertyBag    m_Bag;



    public EntityPropertyDescriptor( EntityTypePropertyBag Bag, MapProject.EntityProperty Property )
      : base( "EntityProperty" + Property.ID, new Attribute[] { new DescriptionAttribute( Property.Description ?? "" ) } )
    {
      m_Bag         = Bag;
      this.Property = Property;
    }



    public override string DisplayName
    {
      get
      {
        return string.IsNullOrEmpty( Property.Name ) ? "(unnamed)" : Property.Name;
      }
    }



    public override string Description
    {
      get
      {
        return Property.Description ?? "";
      }
    }



    public override Type ComponentType
    {
      get
      {
        return typeof( EntityTypePropertyBag );
      }
    }



    public override bool IsReadOnly
    {
      get
      {
        return false;
      }
    }



    public override Type PropertyType
    {
      get
      {
        switch ( Property.Kind )
        {
          case MapProject.EntityPropertyKind.BOOL:
            return typeof( bool );
          case MapProject.EntityPropertyKind.WORD:
            return typeof( ushort );
          default:
            return typeof( byte );
        }
      }
    }



    /// <summary>The type's value as the row's own type (bool / byte / ushort).</summary>
    public override object GetValue( object Component )
    {
      int value = MapProject.EntityPropertyValueOf( m_Bag.Type, Property );
      switch ( Property.Kind )
      {
        case MapProject.EntityPropertyKind.BOOL:
          return ( value != 0 );
        case MapProject.EntityPropertyKind.WORD:
          return (ushort)value;
        default:
          return (byte)value;
      }
    }



    /// <summary>Writes the value to the type (clamped to the kind's range); only a change marks the document.</summary>
    public override void SetValue( object Component, object Value )
    {
      int newValue;
      if ( Value is bool )
      {
        newValue = ( (bool)Value ) ? 1 : 0;
      }
      else
      {
        try
        {
          newValue = Convert.ToInt32( Value );
        }
        catch ( Exception )
        {
          return;
        }
      }
      newValue = Math.Max( 0, Math.Min( MapProject.EntityPropertyMaxValue( Property.Kind ), newValue ) );
      if ( newValue == MapProject.EntityPropertyValueOf( m_Bag.Type, Property ) )
      {
        return;
      }
      MapProject.SetEntityPropertyValue( m_Bag.Type, Property, newValue );
      OnValueChanged( Component, EventArgs.Empty );
      m_Bag.RaiseChanged();
    }



    public override bool CanResetValue( object Component )
    {
      return MapProject.EntityPropertyValueOf( m_Bag.Type, Property ) != 0;
    }



    public override void ResetValue( object Component )
    {
      SetValue( Component, 0 );
    }



    /// <summary>True (the grid shows the value bold) when it is not the default 0 / false.</summary>
    public override bool ShouldSerializeValue( object Component )
    {
      return MapProject.EntityPropertyValueOf( m_Bag.Type, Property ) != 0;
    }
  }
}
