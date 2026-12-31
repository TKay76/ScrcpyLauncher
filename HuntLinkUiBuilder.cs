using System.Windows;
using System.Windows.Markup;

namespace ScrcpyLauncher
{
    internal static class HuntLinkUiBuilder
    {
        public static UIElement Build()
        {
            string xaml = @"
<Grid xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
      xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
      Background='{DynamicResource BgCanvas}'>
  <Grid.Resources>
    <!-- Dynamic Theme Palette (Light Parchment default; updated live for Dark Gold Hunter mode) -->
    <SolidColorBrush x:Key='BgCanvas' Color='#F5F1E8'/>
    <SolidColorBrush x:Key='BgSidebar' Color='#ECE5D5'/>
    <SolidColorBrush x:Key='BgCard' Color='#FFFDF8'/>
    <SolidColorBrush x:Key='BgCardAlt' Color='#FBF8F1'/>
    <SolidColorBrush x:Key='BgCardHover' Color='#FBF8F1'/>
    <SolidColorBrush x:Key='BgInput' Color='#FFFFFF'/>
    <SolidColorBrush x:Key='BgInputReadonly' Color='#F5F1E8'/>
    <SolidColorBrush x:Key='BgSubtle' Color='#EFE9DC'/>
    <SolidColorBrush x:Key='BgBtnHover' Color='#F3ECE0'/>
    <SolidColorBrush x:Key='BgNavHover' Color='#E3DAC8'/>
    <SolidColorBrush x:Key='BdCard' Color='#DDD4C3'/>
    <SolidColorBrush x:Key='BdInput' Color='#D4C9B4'/>
    <SolidColorBrush x:Key='BdInputHover' Color='#B8AD96'/>
    <SolidColorBrush x:Key='FgPrimary' Color='#1F2922'/>
    <SolidColorBrush x:Key='FgBody' Color='#2C2822'/>
    <SolidColorBrush x:Key='FgMuted' Color='#5C5548'/>
    <SolidColorBrush x:Key='FgHint' Color='#8F8677'/>
    <SolidColorBrush x:Key='AccentGreenBg' Color='#2C5E3F'/>
    <SolidColorBrush x:Key='AccentGreenHover' Color='#234B32'/>
    <SolidColorBrush x:Key='AccentGreenPressed' Color='#1A3A26'/>
    <SolidColorBrush x:Key='AccentGreenSoftBg' Color='#E6EFE9'/>
    <SolidColorBrush x:Key='AccentGreenSoftBd' Color='#B8D0C0'/>
    <SolidColorBrush x:Key='AccentGreenSoftFg' Color='#1E462E'/>
    <SolidColorBrush x:Key='AccentGoldSoftBg' Color='#FDF6E7'/>
    <SolidColorBrush x:Key='AccentGoldSoftBd' Color='#E6C98B'/>
    <SolidColorBrush x:Key='AccentGoldSoftFg' Color='#8C5E14'/>
    <SolidColorBrush x:Key='AccentRedSoftBg' Color='#FEF2F2'/>
    <SolidColorBrush x:Key='AccentRedSoftBd' Color='#FECACA'/>
    <SolidColorBrush x:Key='AccentRedSoftFg' Color='#B91C1C'/>
    <SolidColorBrush x:Key='ScrollThumb' Color='#C7BCA8'/>
    <SolidColorBrush x:Key='ScrollThumbHover' Color='#A89C85'/>
    <SolidColorBrush x:Key='LogDrawerBg' Color='#1B241E'/>

    <!-- Zero-Shader Card Style (No DropShadowEffect to guarantee 0% DWM GPU stutter) -->
    <Style TargetType='Border' x:Key='Card'>
      <Setter Property='Background' Value='{DynamicResource BgCard}'/>
      <Setter Property='BorderBrush' Value='{DynamicResource BdCard}'/>
      <Setter Property='BorderThickness' Value='1'/>
      <Setter Property='CornerRadius' Value='12'/>
      <Setter Property='Padding' Value='13,9'/>
      <Setter Property='Margin' Value='0,0,0,7'/>
    </Style>
    <Style TargetType='Border' x:Key='StepBadge'>
      <Setter Property='Background' Value='{DynamicResource AccentGreenSoftBg}'/>
      <Setter Property='BorderBrush' Value='{DynamicResource AccentGreenSoftBd}'/>
      <Setter Property='BorderThickness' Value='1'/>
      <Setter Property='CornerRadius' Value='10'/>
      <Setter Property='Width' Value='20'/>
      <Setter Property='Height' Value='20'/>
      <Setter Property='Margin' Value='0,0,8,0'/>
      <Setter Property='VerticalAlignment' Value='Center'/>
    </Style>
    <Style TargetType='TextBlock' x:Key='StepNum'>
      <Setter Property='FontSize' Value='11'/>
      <Setter Property='FontWeight' Value='Bold'/>
      <Setter Property='Foreground' Value='{DynamicResource AccentGreenSoftFg}'/>
      <Setter Property='HorizontalAlignment' Value='Center'/>
      <Setter Property='VerticalAlignment' Value='Center'/>
    </Style>
    <Style TargetType='TextBlock' x:Key='SectionTitle'>
      <Setter Property='FontSize' Value='13'/>
      <Setter Property='FontWeight' Value='Bold'/>
      <Setter Property='Foreground' Value='{DynamicResource FgPrimary}'/>
      <Setter Property='VerticalAlignment' Value='Center'/>
    </Style>
    <Style TargetType='TextBlock' x:Key='FieldLabel'>
      <Setter Property='FontSize' Value='12'/>
      <Setter Property='Foreground' Value='{DynamicResource FgMuted}'/>
      <Setter Property='VerticalAlignment' Value='Center'/>
      <Setter Property='Margin' Value='0,0,7,0'/>
    </Style>

    <!-- Custom Slim ScrollBar -->
    <Style TargetType='ScrollBar'>
      <Setter Property='SnapsToDevicePixels' Value='True'/>
      <Setter Property='OverridesDefaultStyle' Value='True'/>
      <Style.Triggers>
        <Trigger Property='Orientation' Value='Vertical'>
          <Setter Property='Width' Value='8'/>
          <Setter Property='Height' Value='Auto'/>
          <Setter Property='Template'>
            <Setter.Value>
              <ControlTemplate TargetType='ScrollBar'>
                <Grid Background='Transparent' Width='8'>
                  <Track x:Name='PART_Track' IsDirectionReversed='True'>
                    <Track.Thumb>
                      <Thumb Margin='1,2'>
                        <Thumb.Template>
                          <ControlTemplate TargetType='Thumb'>
                            <Border x:Name='tb' Background='{DynamicResource ScrollThumb}' CornerRadius='3'/>
                            <ControlTemplate.Triggers>
                              <Trigger Property='IsMouseOver' Value='True'>
                                <Setter TargetName='tb' Property='Background' Value='{DynamicResource ScrollThumbHover}'/>
                              </Trigger>
                            </ControlTemplate.Triggers>
                          </ControlTemplate>
                        </Thumb.Template>
                      </Thumb>
                    </Track.Thumb>
                  </Track>
                </Grid>
              </ControlTemplate>
            </Setter.Value>
          </Setter>
        </Trigger>
        <Trigger Property='Orientation' Value='Horizontal'>
          <Setter Property='Height' Value='8'/>
          <Setter Property='Width' Value='Auto'/>
          <Setter Property='Template'>
            <Setter.Value>
              <ControlTemplate TargetType='ScrollBar'>
                <Grid Background='Transparent' Height='8'>
                  <Track x:Name='PART_Track' IsDirectionReversed='False'>
                    <Track.Thumb>
                      <Thumb Margin='2,1'>
                        <Thumb.Template>
                          <ControlTemplate TargetType='Thumb'>
                            <Border x:Name='tb' Background='{DynamicResource ScrollThumb}' CornerRadius='3'/>
                            <ControlTemplate.Triggers>
                              <Trigger Property='IsMouseOver' Value='True'>
                                <Setter TargetName='tb' Property='Background' Value='{DynamicResource ScrollThumbHover}'/>
                              </Trigger>
                            </ControlTemplate.Triggers>
                          </ControlTemplate>
                        </Thumb.Template>
                      </Thumb>
                    </Track.Thumb>
                  </Track>
                </Grid>
              </ControlTemplate>
            </Setter.Value>
          </Setter>
        </Trigger>
      </Style.Triggers>
    </Style>

    <!-- Custom Rounded Slider -->
    <Style TargetType='Slider'>
      <Setter Property='OverridesDefaultStyle' Value='True'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Slider'>
            <Grid VerticalAlignment='Center' Height='20'>
              <Border Height='4' CornerRadius='2' Background='{DynamicResource BdInput}' VerticalAlignment='Center'/>
              <Track x:Name='PART_Track'>
                <Track.DecreaseRepeatButton>
                  <RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>
                    <RepeatButton.Template>
                      <ControlTemplate TargetType='RepeatButton'>
                        <Border Background='{DynamicResource AccentGreenBg}' Height='4' CornerRadius='2'/>
                      </ControlTemplate>
                    </RepeatButton.Template>
                  </RepeatButton>
                </Track.DecreaseRepeatButton>
                <Track.IncreaseRepeatButton>
                  <RepeatButton Command='Slider.IncreaseLarge' Focusable='False'>
                    <RepeatButton.Template>
                      <ControlTemplate TargetType='RepeatButton'>
                        <Border Background='Transparent' Height='14'/>
                      </ControlTemplate>
                    </RepeatButton.Template>
                  </RepeatButton>
                </Track.IncreaseRepeatButton>
                <Track.Thumb>
                  <Thumb Width='14' Height='14'>
                    <Thumb.Template>
                      <ControlTemplate TargetType='Thumb'>
                        <Ellipse x:Name='th' Width='14' Height='14' Fill='{DynamicResource AccentGreenBg}' Stroke='#FFFDF8' StrokeThickness='2'/>
                        <ControlTemplate.Triggers>
                          <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='th' Property='Fill' Value='#B8832A'/>
                          </Trigger>
                        </ControlTemplate.Triggers>
                      </ControlTemplate>
                    </Thumb.Template>
                  </Thumb>
                </Track.Thumb>
              </Track>
            </Grid>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <!-- Custom Rounded CheckBox -->
    <Style TargetType='CheckBox'>
      <Setter Property='OverridesDefaultStyle' Value='True'/>
      <Setter Property='FontSize' Value='12'/>
      <Setter Property='Foreground' Value='{DynamicResource FgBody}'/>
      <Setter Property='Margin' Value='0,0,14,6'/>
      <Setter Property='VerticalContentAlignment' Value='Center'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='CheckBox'>
            <Grid Background='Transparent'>
              <Grid.ColumnDefinitions>
                <ColumnDefinition Width='Auto'/>
                <ColumnDefinition Width='*'/>
              </Grid.ColumnDefinitions>
              <Border x:Name='box' Grid.Column='0' Width='15' Height='15' CornerRadius='4' Background='{DynamicResource BgInput}' BorderBrush='{DynamicResource BdInput}' BorderThickness='1.2' VerticalAlignment='Center' Margin='0,0,6,0'>
                <Path x:Name='chk' Data='M 2,5.5 L 5,8.5 L 10.5,2.5' Stroke='#FFFFFF' StrokeThickness='1.8' StrokeStartLineCap='Round' StrokeEndLineCap='Round' Visibility='Collapsed' HorizontalAlignment='Center' VerticalAlignment='Center'/>
              </Border>
              <ContentPresenter Grid.Column='1' VerticalAlignment='Center' RecognizesAccessKey='True'/>
            </Grid>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='box' Property='BorderBrush' Value='{DynamicResource AccentGreenBg}'/>
              </Trigger>
              <Trigger Property='IsChecked' Value='True'>
                <Setter TargetName='box' Property='Background' Value='{DynamicResource AccentGreenBg}'/>
                <Setter TargetName='box' Property='BorderBrush' Value='{DynamicResource AccentGreenBg}'/>
                <Setter TargetName='chk' Property='Visibility' Value='Visible'/>
              </Trigger>
              <Trigger Property='IsEnabled' Value='False'>
                <Setter Property='Opacity' Value='0.48'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <!-- Custom ComboBox + ComboBoxItem -->
    <Style TargetType='ComboBoxItem'>
      <Setter Property='SnapsToDevicePixels' Value='True'/>
      <Setter Property='OverridesDefaultStyle' Value='True'/>
      <Setter Property='Foreground' Value='{DynamicResource FgPrimary}'/>
      <Setter Property='Padding' Value='8,5'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='ComboBoxItem'>
            <Border x:Name='bd' Background='Transparent' CornerRadius='5' Padding='{TemplateBinding Padding}'>
              <ContentPresenter VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsHighlighted' Value='True'>
                <Setter TargetName='bd' Property='Background' Value='{DynamicResource BgBtnHover}'/>
              </Trigger>
              <Trigger Property='IsSelected' Value='True'>
                <Setter TargetName='bd' Property='Background' Value='{DynamicResource AccentGreenSoftBg}'/>
                <Setter Property='Foreground' Value='{DynamicResource AccentGreenSoftFg}'/>
                <Setter Property='FontWeight' Value='SemiBold'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style TargetType='ComboBox'>
      <Setter Property='OverridesDefaultStyle' Value='True'/>
      <Setter Property='SnapsToDevicePixels' Value='True'/>
      <Setter Property='Height' Value='30'/>
      <Setter Property='FontSize' Value='12'/>
      <Setter Property='VerticalContentAlignment' Value='Center'/>
      <Setter Property='Background' Value='{DynamicResource BgInput}'/>
      <Setter Property='Foreground' Value='{DynamicResource FgPrimary}'/>
      <Setter Property='BorderBrush' Value='{DynamicResource BdInput}'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='ComboBox'>
            <Grid>
              <ToggleButton x:Name='ToggleButton' Focusable='False' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}' ClickMode='Press'>
                <ToggleButton.Template>
                  <ControlTemplate TargetType='ToggleButton'>
                    <Border x:Name='bd' Background='{DynamicResource BgInput}' BorderBrush='{DynamicResource BdInput}' BorderThickness='1' CornerRadius='7'>
                      <Grid>
                        <Grid.ColumnDefinitions>
                          <ColumnDefinition Width='*'/>
                          <ColumnDefinition Width='22'/>
                        </Grid.ColumnDefinitions>
                        <Path Grid.Column='1' Data='M 0 0 L 4 4 L 8 0 Z' Fill='{DynamicResource FgMuted}' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                      </Grid>
                    </Border>
                    <ControlTemplate.Triggers>
                      <Trigger Property='IsMouseOver' Value='True'>
                        <Setter TargetName='bd' Property='BorderBrush' Value='{DynamicResource AccentGreenBg}'/>
                      </Trigger>
                      <Trigger Property='IsChecked' Value='True'>
                        <Setter TargetName='bd' Property='BorderBrush' Value='{DynamicResource AccentGreenBg}'/>
                        <Setter TargetName='bd' Property='BorderThickness' Value='1.5'/>
                      </Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate>
                </ToggleButton.Template>
              </ToggleButton>
              <ContentPresenter x:Name='ContentSite' IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' ContentTemplateSelector='{TemplateBinding ItemTemplateSelector}' Margin='8,2,24,2' VerticalAlignment='Center' HorizontalAlignment='Left'/>
              <TextBox x:Name='PART_EditableTextBox' Visibility='Hidden' IsReadOnly='{TemplateBinding IsReadOnly}' Background='Transparent' Foreground='{DynamicResource FgPrimary}' CaretBrush='{DynamicResource FgPrimary}' BorderThickness='0' Height='Auto' Padding='0' Margin='8,2,24,2' VerticalAlignment='Center' Focusable='True'>
                <TextBox.Template>
                  <ControlTemplate TargetType='TextBox'>
                    <ScrollViewer x:Name='PART_ContentHost' VerticalAlignment='Center'/>
                  </ControlTemplate>
                </TextBox.Template>
              </TextBox>
              <Popup x:Name='Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>
                <Grid MinWidth='{TemplateBinding ActualWidth}' MaxHeight='{TemplateBinding MaxDropDownHeight}' Margin='0,2,0,0'>
                  <Border Background='{DynamicResource BgInput}' BorderBrush='{DynamicResource BdCard}' BorderThickness='1' CornerRadius='8' Padding='3'>
                    <ScrollViewer SnapsToDevicePixels='True'>
                      <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Contained'/>
                    </ScrollViewer>
                  </Border>
                </Grid>
              </Popup>
            </Grid>
            <ControlTemplate.Triggers>
              <Trigger Property='IsEditable' Value='True'>
                <Setter Property='IsTabStop' Value='False'/>
                <Setter TargetName='PART_EditableTextBox' Property='Visibility' Value='Visible'/>
                <Setter TargetName='ContentSite' Property='Visibility' Value='Hidden'/>
              </Trigger>
              <Trigger Property='IsEnabled' Value='False'>
                <Setter Property='Opacity' Value='0.48'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <!-- Sidebar Navigation RadioButton -->
    <Style TargetType='RadioButton' x:Key='NavItem'>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Height' Value='41'/>
      <Setter Property='Margin' Value='10,3,10,3'/>
      <Setter Property='Foreground' Value='{DynamicResource FgBody}'/>
      <Setter Property='FontSize' Value='13'/>
      <Setter Property='FontWeight' Value='SemiBold'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='RadioButton'>
            <Border x:Name='bg' Background='Transparent' CornerRadius='10' Padding='12,0'>
              <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Left'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='bg' Property='Background' Value='{DynamicResource BgNavHover}'/>
              </Trigger>
              <Trigger Property='IsChecked' Value='True'>
                <Setter TargetName='bg' Property='Background' Value='{DynamicResource AccentGreenBg}'/>
                <Setter Property='Foreground' Value='#FFFDF8'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <!-- Large Mode Selector Card -->
    <Style TargetType='RadioButton' x:Key='ModeCard'>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='RadioButton'>
            <Border x:Name='bd' Background='{DynamicResource BgCard}' BorderBrush='{DynamicResource BdCard}' BorderThickness='1.5' CornerRadius='12' Padding='10,10'>
              <Grid>
                <Border x:Name='chkBadge' HorizontalAlignment='Right' VerticalAlignment='Top' Width='20' Height='20' CornerRadius='10' Background='#B8832A' Visibility='Collapsed'>
                  <TextBlock Text='✓' FontSize='11' FontWeight='Bold' Foreground='#FFFFFF' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                </Border>
                <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
              </Grid>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='bd' Property='BorderBrush' Value='#7DA18A'/>
                <Setter TargetName='bd' Property='Background' Value='{DynamicResource BgCardHover}'/>
              </Trigger>
              <Trigger Property='IsChecked' Value='True'>
                <Setter TargetName='bd' Property='Background' Value='{DynamicResource AccentGreenSoftBg}'/>
                <Setter TargetName='bd' Property='BorderBrush' Value='{DynamicResource AccentGreenBg}'/>
                <Setter TargetName='bd' Property='BorderThickness' Value='2'/>
                <Setter TargetName='chkBadge' Property='Visibility' Value='Visible'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <!-- One-Click Visual Preset Pill -->
    <Style TargetType='Button' x:Key='PresetPill'>
      <Setter Property='Height' Value='29'/>
      <Setter Property='Padding' Value='9,3'/>
      <Setter Property='Margin' Value='0,0,5,3'/>
      <Setter Property='FontSize' Value='11.2'/>
      <Setter Property='FontWeight' Value='SemiBold'/>
      <Setter Property='Background' Value='{DynamicResource BgCard}'/>
      <Setter Property='Foreground' Value='{DynamicResource FgBody}'/>
      <Setter Property='BorderBrush' Value='{DynamicResource BdInput}'/>
      <Setter Property='BorderThickness' Value='1.5'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Button'>
            <Border x:Name='bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='15' Padding='{TemplateBinding Padding}'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='bd' Property='BorderBrush' Value='{DynamicResource AccentGreenBg}'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <!-- Standard TextBox -->
    <Style TargetType='TextBox'>
      <Setter Property='Height' Value='30'/>
      <Setter Property='Padding' Value='8,3'/>
      <Setter Property='FontSize' Value='12'/>
      <Setter Property='VerticalContentAlignment' Value='Center'/>
      <Setter Property='Background' Value='{DynamicResource BgInput}'/>
      <Setter Property='Foreground' Value='{DynamicResource FgPrimary}'/>
      <Setter Property='CaretBrush' Value='{DynamicResource FgPrimary}'/>
      <Setter Property='BorderBrush' Value='{DynamicResource BdInput}'/>
      <Setter Property='BorderThickness' Value='1'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='TextBox'>
            <Border x:Name='bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='7' Padding='{TemplateBinding Padding}'>
              <ScrollViewer x:Name='PART_ContentHost' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsKeyboardFocused' Value='True'>
                <Setter TargetName='bd' Property='BorderBrush' Value='{DynamicResource AccentGreenBg}'/>
                <Setter TargetName='bd' Property='BorderThickness' Value='1.5'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <!-- Buttons -->
    <Style TargetType='Button' x:Key='SubBtn'>
      <Setter Property='Height' Value='30'/>
      <Setter Property='Padding' Value='11,4'/>
      <Setter Property='FontSize' Value='12'/>
      <Setter Property='FontWeight' Value='Medium'/>
      <Setter Property='Background' Value='{DynamicResource BgCard}'/>
      <Setter Property='Foreground' Value='{DynamicResource FgBody}'/>
      <Setter Property='BorderBrush' Value='{DynamicResource BdInput}'/>
      <Setter Property='BorderThickness' Value='1'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Button'>
            <Border x:Name='bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='7' Padding='{TemplateBinding Padding}'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='bd' Property='Background' Value='{DynamicResource BgBtnHover}'/>
                <Setter TargetName='bd' Property='BorderBrush' Value='{DynamicResource BdInputHover}'/>
              </Trigger>
              <Trigger Property='IsEnabled' Value='False'>
                <Setter TargetName='bd' Property='Opacity' Value='0.45'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style TargetType='Button' x:Key='SoftGreenBtn' BasedOn='{StaticResource SubBtn}'>
      <Setter Property='Background' Value='{DynamicResource AccentGreenSoftBg}'/>
      <Setter Property='Foreground' Value='{DynamicResource AccentGreenSoftFg}'/>
      <Setter Property='BorderBrush' Value='{DynamicResource AccentGreenSoftBd}'/>
      <Setter Property='FontWeight' Value='SemiBold'/>
    </Style>
    <Style TargetType='Button' x:Key='SoftGoldBtn' BasedOn='{StaticResource SubBtn}'>
      <Setter Property='Background' Value='{DynamicResource AccentGoldSoftBg}'/>
      <Setter Property='Foreground' Value='{DynamicResource AccentGoldSoftFg}'/>
      <Setter Property='BorderBrush' Value='{DynamicResource AccentGoldSoftBd}'/>
      <Setter Property='FontWeight' Value='SemiBold'/>
    </Style>
    <Style TargetType='Button' x:Key='SoftRedBtn' BasedOn='{StaticResource SubBtn}'>
      <Setter Property='Background' Value='{DynamicResource AccentRedSoftBg}'/>
      <Setter Property='Foreground' Value='{DynamicResource AccentRedSoftFg}'/>
      <Setter Property='BorderBrush' Value='{DynamicResource AccentRedSoftBd}'/>
      <Setter Property='FontWeight' Value='SemiBold'/>
    </Style>
    <Style TargetType='Button' x:Key='PrimaryBtn'>
      <Setter Property='Height' Value='42'/>
      <Setter Property='Padding' Value='14,8'/>
      <Setter Property='FontSize' Value='13.5'/>
      <Setter Property='FontWeight' Value='Bold'/>
      <Setter Property='Background' Value='{DynamicResource AccentGreenBg}'/>
      <Setter Property='Foreground' Value='#FFFDF8'/>
      <Setter Property='BorderBrush' Value='#B8832A'/>
      <Setter Property='BorderThickness' Value='1.5'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Button'>
            <Border x:Name='bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='10' Padding='{TemplateBinding Padding}'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='bd' Property='Background' Value='{DynamicResource AccentGreenHover}'/>
              </Trigger>
              <Trigger Property='IsPressed' Value='True'>
                <Setter TargetName='bd' Property='Background' Value='{DynamicResource AccentGreenPressed}'/>
              </Trigger>
              <Trigger Property='IsEnabled' Value='False'>
                <Setter TargetName='bd' Property='Opacity' Value='0.48'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style TargetType='Button' x:Key='DangerBtn' BasedOn='{StaticResource PrimaryBtn}'>
      <Setter Property='Background' Value='#B91C1C'/>
      <Setter Property='BorderBrush' Value='#991B1B'/>
      <Setter Property='Padding' Value='12,8'/>
    </Style>
    <Style TargetType='Button' x:Key='ActionSubBtn' BasedOn='{StaticResource SubBtn}'>
      <Setter Property='Height' Value='42'/>
      <Setter Property='Padding' Value='9,6'/>
      <Setter Property='FontSize' Value='12'/>
      <Setter Property='FontWeight' Value='SemiBold'/>
    </Style>
    <Style TargetType='Button' x:Key='DarkGhostBtn'>
      <Setter Property='Height' Value='24'/>
      <Setter Property='Padding' Value='8,2'/>
      <Setter Property='FontSize' Value='11'/>
      <Setter Property='Background' Value='#26332B'/>
      <Setter Property='Foreground' Value='#E6EFE9'/>
      <Setter Property='BorderBrush' Value='#3E5246'/>
      <Setter Property='BorderThickness' Value='1'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Button'>
            <Border x:Name='bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='5' Padding='{TemplateBinding Padding}'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='bd' Property='Background' Value='#34463B'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
  </Grid.Resources>

  <Grid.ColumnDefinitions>
    <ColumnDefinition Width='176'/>
    <ColumnDefinition Width='*'/>
  </Grid.ColumnDefinitions>

  <!-- LEFT SIDEBAR -->
  <Border Grid.Column='0' Background='{DynamicResource BgSidebar}' BorderBrush='{DynamicResource BdCard}' BorderThickness='0,0,1,0'>
    <DockPanel LastChildFill='False'>
      <!-- Brand Header -->
      <StackPanel DockPanel.Dock='Top' Margin='12,16,10,14'>
        <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
          <Border Width='26' Height='26' CornerRadius='7' Background='{DynamicResource AccentGreenBg}' BorderBrush='#B8832A' BorderThickness='1.5' Margin='0,0,7,0'>
            <TextBlock Text='⚔' FontSize='13' Foreground='#F5D996' HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <StackPanel VerticalAlignment='Center'>
            <StackPanel Orientation='Horizontal'>
              <TextBlock Text='HuntLink' FontSize='16' FontWeight='Bold' Foreground='{DynamicResource FgPrimary}'/>
              <Border Background='{DynamicResource AccentGoldSoftBg}' BorderBrush='{DynamicResource AccentGoldSoftBd}' BorderThickness='1' CornerRadius='5' Padding='4,1' Margin='4,0,0,0' VerticalAlignment='Center'>
                <TextBlock x:Name='txtBrandVer' Text='v2.2.3' FontSize='9' FontWeight='Bold' Foreground='{DynamicResource AccentGoldSoftFg}'/>
              </Border>
            </StackPanel>
            <TextBlock Text='MHO PC Companion' FontSize='9.5' Foreground='{DynamicResource FgMuted}' Margin='1,-1,0,0'/>
          </StackPanel>
        </StackPanel>
      </StackPanel>

      <!-- 5 Navigation Items -->
      <StackPanel DockPanel.Dock='Top'>
        <RadioButton x:Name='navHome' GroupName='MainNav' Style='{StaticResource NavItem}' IsChecked='True'>
          <StackPanel Orientation='Horizontal'>
            <TextBlock Text='🏠' Margin='0,0,9,0' FontSize='14'/>
            <TextBlock x:Name='txtNavHome' Text='홈 · 실행'/>
          </StackPanel>
        </RadioButton>
        <RadioButton x:Name='navKeymap' GroupName='MainNav' Style='{StaticResource NavItem}'>
          <StackPanel Orientation='Horizontal'>
            <TextBlock Text='🎮' Margin='0,0,9,0' FontSize='14'/>
            <TextBlock x:Name='txtNavKeymap' Text='키 매핑'/>
          </StackPanel>
        </RadioButton>
        <RadioButton x:Name='navQuest' GroupName='MainNav' Style='{StaticResource NavItem}'>
          <StackPanel Orientation='Horizontal'>
            <TextBlock Text='📋' Margin='0,0,9,0' FontSize='14'/>
            <TextBlock x:Name='txtNavQuest' Text='퀘스트 플래너'/>
          </StackPanel>
        </RadioButton>
        <RadioButton x:Name='navCodex' GroupName='MainNav' Style='{StaticResource NavItem}'>
          <StackPanel Orientation='Horizontal'>
            <TextBlock Text='📖' Margin='0,0,9,0' FontSize='14'/>
            <TextBlock x:Name='txtNavCodex' Text='몬스터 도감'/>
          </StackPanel>
        </RadioButton>
        <RadioButton x:Name='navAdvanced' GroupName='MainNav' Style='{StaticResource NavItem}'>
          <StackPanel Orientation='Horizontal'>
            <TextBlock Text='⚙️' Margin='0,0,9,0' FontSize='14'/>
            <TextBlock x:Name='txtNavAdvanced' Text='고급 설정'/>
          </StackPanel>
        </RadioButton>
      </StackPanel>

      <!-- Sidebar Footer: Update + scrcpy status + Theme + Language -->
      <StackPanel DockPanel.Dock='Bottom' Margin='12,0,12,14'>
        <Button x:Name='btnUpdate' Content='새 버전' Style='{StaticResource SoftGoldBtn}' Height='28' FontSize='11.5' Margin='0,0,0,7' Visibility='Collapsed'/>
        <Border x:Name='bdScrcpyStatus' Background='{DynamicResource AccentGreenSoftBg}' BorderBrush='{DynamicResource AccentGreenSoftBd}' BorderThickness='1' CornerRadius='8' Padding='8,5' Margin='0,0,0,7'>
          <TextBlock x:Name='txtScrcpyStatus' Text='scrcpy 확인 중...' FontSize='11' FontWeight='SemiBold' Foreground='{DynamicResource AccentGreenSoftFg}' TextTrimming='CharacterEllipsis' HorizontalAlignment='Center'/>
        </Border>
        <Button x:Name='btnDownloadScrcpy' Content='scrcpy 다운로드' Style='{StaticResource SoftRedBtn}' Height='26' FontSize='11' Margin='0,0,0,7' Visibility='Collapsed'/>
        <Button x:Name='btnThemeToggle' Content='🌙 다크 모드' Style='{StaticResource SubBtn}' Height='26' FontSize='11' Margin='0,0,0,6'/>
        <ComboBox x:Name='cmbLanguage' Height='27' FontSize='11'>
          <ComboBoxItem Content='한국어' Tag='ko'/>
          <ComboBoxItem Content='English' Tag='en'/>
          <ComboBoxItem Content='日本語' Tag='ja'/>
        </ComboBox>
      </StackPanel>
    </DockPanel>
  </Border>

  <!-- RIGHT MAIN CONTENT AREA -->
  <Grid Grid.Column='1' Margin='18,14,18,14'>
    <Grid.RowDefinitions>
      <RowDefinition Height='*'/>
      <RowDefinition Height='Auto'/>
      <RowDefinition Height='Auto'/>
      <RowDefinition Height='Auto'/>
    </Grid.RowDefinitions>

    <!-- PAGE CONTAINER -->
    <Grid Grid.Row='0'>
      <!-- 1. HOME & PLAY PAGE -->
      <ScrollViewer x:Name='pageHome' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'>
        <StackPanel>
          <!-- Device Connection Bar -->
          <Border Style='{StaticResource Card}' Padding='12,10'>
            <StackPanel>
              <Grid>
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width='*'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='Auto'/>
                </Grid.ColumnDefinitions>
                <ComboBox x:Name='cmbDevices' Grid.Column='0' Margin='0,0,7,0'/>
                <Button x:Name='btnRefreshDevices' Grid.Column='1' Content='새로고침' Style='{StaticResource SubBtn}' Margin='0,0,5,0'/>
                <Button x:Name='btnUsbToWifi' Grid.Column='2' Content='유선 → 무선' Style='{StaticResource SoftGreenBtn}' Margin='0,0,5,0'/>
                <Button x:Name='btnDisconnectWifi' Grid.Column='3' Content='무선 해제' Style='{StaticResource SubBtn}' Margin='0,0,5,0'/>
                <Button x:Name='btnRestartAdb' Grid.Column='4' Content='ADB 재시작' Style='{StaticResource SoftGoldBtn}'/>
              </Grid>
              <DockPanel x:Name='pnlConnStatus' Margin='0,7,0,0' Visibility='Collapsed'>
                <Border x:Name='bdConnBadge' DockPanel.Dock='Left' Background='{DynamicResource AccentGreenSoftBg}' BorderBrush='{DynamicResource AccentGreenSoftBd}' BorderThickness='1' CornerRadius='10' Padding='9,2' Margin='0,0,6,0' VerticalAlignment='Center'>
                  <TextBlock x:Name='txtConnBadge' Text='' FontSize='11' FontWeight='Bold' Foreground='{DynamicResource AccentGreenSoftFg}'/>
                </Border>
                <Border x:Name='bdBattBadge' DockPanel.Dock='Left' Background='{DynamicResource AccentGreenSoftBg}' BorderBrush='{DynamicResource AccentGreenSoftBd}' BorderThickness='1' CornerRadius='10' Padding='9,2' Margin='0,0,8,0' VerticalAlignment='Center' Visibility='Collapsed'>
                  <TextBlock x:Name='txtBattBadge' Text='' FontSize='11' FontWeight='Bold' Foreground='{DynamicResource AccentGreenSoftFg}'/>
                </Border>
                <TextBlock x:Name='txtConnDetail' Text='' FontSize='11' Foreground='{DynamicResource FgMuted}' VerticalAlignment='Center' TextTrimming='CharacterEllipsis'/>
              </DockPanel>
            </StackPanel>
          </Border>

          <!-- Control Mode 3 Big Cards -->
          <UniformGrid Columns='3' Margin='0,1,0,5'>
            <RadioButton x:Name='rbModeKeymap' GroupName='CtrlMode' Style='{StaticResource ModeCard}' Margin='0,0,7,0' IsChecked='True'>
              <StackPanel HorizontalAlignment='Center'>
                <TextBlock Text='⌨️🖱️' FontSize='23' HorizontalAlignment='Center' Margin='0,0,0,5'/>
                <TextBlock x:Name='txtModeKmTitle' Text='키보드 + 마우스' FontSize='13' FontWeight='Bold' Foreground='{DynamicResource FgPrimary}' HorizontalAlignment='Center'/>
                <TextBlock x:Name='txtModeKmSub' Text='WASD · 시점 회전 · 스킬 매핑' FontSize='11' Foreground='{DynamicResource FgMuted}' HorizontalAlignment='Center' Margin='0,3,0,0'/>
              </StackPanel>
            </RadioButton>
            <RadioButton x:Name='rbModeGamepad' GroupName='CtrlMode' Style='{StaticResource ModeCard}' Margin='4,0,4,0'>
              <StackPanel HorizontalAlignment='Center'>
                <TextBlock Text='🎮' FontSize='23' HorizontalAlignment='Center' Margin='0,0,0,5'/>
                <TextBlock x:Name='txtModeGpTitle' Text='게임패드 (Xbox / PS)' FontSize='13' FontWeight='Bold' Foreground='{DynamicResource FgPrimary}' HorizontalAlignment='Center'/>
                <TextBlock x:Name='txtModeGpSub' Text='물리 컨트롤러 · 보조 키 지원' FontSize='11' Foreground='{DynamicResource FgMuted}' HorizontalAlignment='Center' Margin='0,3,0,0'/>
              </StackPanel>
            </RadioButton>
            <RadioButton x:Name='rbModeNormal' GroupName='CtrlMode' Style='{StaticResource ModeCard}' Margin='7,0,0,0'>
              <StackPanel HorizontalAlignment='Center'>
                <TextBlock Text='📱' FontSize='23' HorizontalAlignment='Center' Margin='0,0,0,5'/>
                <TextBlock x:Name='txtModeNmTitle' Text='일반 미러링' FontSize='13' FontWeight='Bold' Foreground='{DynamicResource FgPrimary}' HorizontalAlignment='Center'/>
                <TextBlock x:Name='txtModeNmSub' Text='일반 터치 · 마우스 · 영상 시청' FontSize='11' Foreground='{DynamicResource FgMuted}' HorizontalAlignment='Center' Margin='0,3,0,0'/>
              </StackPanel>
            </RadioButton>
          </UniformGrid>
          <TextBlock x:Name='txtModeSummary' Text='' FontSize='11.2' Foreground='{DynamicResource AccentGreenSoftFg}' FontWeight='SemiBold' Margin='4,0,0,7'/>

          <!-- One-Click Visual Presets (6 Pills) -->
          <TextBlock x:Name='lblPresetsTitle' Text='화면 · 성능 원클릭 프리셋' FontSize='11.5' FontWeight='Bold' Foreground='{DynamicResource FgMuted}' Margin='4,0,0,4'/>
          <WrapPanel Margin='0,0,0,5'>
            <Button x:Name='btnPreset1080' Content='⭐ 추천 1080p' Style='{StaticResource PresetPill}'/>
            <Button x:Name='btnPresetCool' Content='❄️ 저발열 720p' Style='{StaticResource PresetPill}'/>
            <Button x:Name='btnPreset1440' Content='💎 고화질 1440p' Style='{StaticResource PresetPill}'/>
            <Button x:Name='btnPresetMonitor' Content='🖥️ 내 모니터 맞춤' Style='{StaticResource PresetPill}'/>
            <Button x:Name='btnPresetNative' Content='📱 기기 본체 화면' Style='{StaticResource PresetPill}'/>
            <Button x:Name='btnPresetWifi' Content='📶 무선 안정' Style='{StaticResource PresetPill}'/>
          </WrapPanel>

          <!-- Home Mini Quest Planner Summary Card -->
          <Border x:Name='bdHomeQuestCard' Style='{StaticResource Card}' Cursor='Hand' Padding='13,9'>
            <DockPanel>
              <Border DockPanel.Dock='Left' Width='34' Height='34' CornerRadius='9' Background='{DynamicResource AccentGoldSoftBg}' BorderBrush='{DynamicResource AccentGoldSoftBd}' BorderThickness='1' Margin='0,0,11,0' VerticalAlignment='Center'>
                <TextBlock Text='📜' FontSize='16' HorizontalAlignment='Center' VerticalAlignment='Center'/>
              </Border>
              <Button x:Name='btnGoQuestTab' DockPanel.Dock='Right' Content='플래너 열기 →' Style='{StaticResource SoftGreenBtn}' Height='28' VerticalAlignment='Center' Margin='10,0,0,0'/>
              <StackPanel VerticalAlignment='Center'>
                <StackPanel Orientation='Horizontal'>
                  <TextBlock x:Name='lblHomeQuestTitle' Text='긴급 퀘스트 플래너' FontSize='13' FontWeight='Bold' Foreground='{DynamicResource FgPrimary}'/>
                  <TextBlock x:Name='txtHomeQuestMeta' Text='  ·  오늘 완료: 0건  ·  보유: 0 / 10' FontSize='11.5' FontWeight='SemiBold' Foreground='{DynamicResource AccentGreenSoftFg}' VerticalAlignment='Center'/>
                </StackPanel>
                <TextBlock x:Name='txtHomeQuestRec' Text='게임에서 [F7] 목록 일괄 스캔 또는 [F8] 개별 수집으로 추천 조합을 확인하세요.' FontSize='11.5' Foreground='{DynamicResource FgMuted}' Margin='0,2,0,0' TextTrimming='CharacterEllipsis'/>
              </StackPanel>
            </DockPanel>
          </Border>

          <!-- Quick Toggles on Home -->
          <Border Style='{StaticResource Card}' Padding='13,9'>
            <StackPanel>
              <TextBlock x:Name='lblQuickOpts' Text='자주 쓰는 빠른 옵션 (세부 설정은 좌측 [고급 설정] 탭)' FontSize='11.5' FontWeight='SemiBold' Foreground='{DynamicResource FgMuted}' Margin='0,0,0,6'/>
              <WrapPanel>
                <CheckBox x:Name='chkTurnScreenOff' Content='폰 화면 끄기 (-S)'/>
                <CheckBox x:Name='chkFullscreen' Content='전체화면 시작 (-f)'/>
                <CheckBox x:Name='chkAlwaysOnTop' Content='항상 위에 (실시간)'/>
                <CheckBox x:Name='chkRememberWin' Content='창 위치·크기 기억'/>
                <CheckBox x:Name='chkAudioSafe' Content='오디오 안정화'/>
                <CheckBox x:Name='chkAutoMuteBg' Content='다른 창 이동 시 음소거'/>
                <CheckBox x:Name='chkClipboardSync' Content='클립보드 동기화'/>
              </WrapPanel>
            </StackPanel>
          </Border>

          <!-- Home Live Telemetry & Performance Monitor Card -->
          <Border x:Name='bdHomeTelemetry' Style='{StaticResource Card}' Padding='12,8' Margin='0'>
            <StackPanel>
              <DockPanel Margin='0,0,0,5'>
                <Border x:Name='bdTeleStatus' DockPanel.Dock='Right' Background='{DynamicResource BgSubtle}' BorderBrush='{DynamicResource BdInput}' BorderThickness='1' CornerRadius='10' Padding='8,1.5' VerticalAlignment='Center'>
                  <TextBlock x:Name='txtTeleStatus' Text='대기 중' FontSize='10.5' FontWeight='Bold' Foreground='{DynamicResource FgMuted}'/>
                </Border>
                <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
                  <Border Style='{StaticResource StepBadge}'><TextBlock Text='⚡' FontSize='10' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
                  <TextBlock x:Name='txtTeleTitle' Text='실시간 세션 · 성능 모니터' FontSize='12.5' FontWeight='Bold' Foreground='{DynamicResource FgPrimary}' VerticalAlignment='Center'/>
                </StackPanel>
              </DockPanel>
              <UniformGrid Columns='4' Margin='0,0,0,4'>
                <Border Background='{DynamicResource BgCardAlt}' BorderBrush='{DynamicResource BdCard}' BorderThickness='1' CornerRadius='8' Padding='8,5' Margin='0,0,6,0'>
                  <StackPanel>
                    <TextBlock x:Name='lblTeleSpec' Text='적용 스펙' FontSize='10' Foreground='{DynamicResource FgMuted}'/>
                    <TextBlock x:Name='txtTeleSpec' Text='1080p · H.264 20M' FontSize='11.5' FontWeight='Bold' Foreground='{DynamicResource FgPrimary}' Margin='0,2,0,0' TextTrimming='CharacterEllipsis'/>
                  </StackPanel>
                </Border>
                <Border Background='{DynamicResource BgCardAlt}' BorderBrush='{DynamicResource BdCard}' BorderThickness='1' CornerRadius='8' Padding='8,6' Margin='0,0,6,0'>
                  <StackPanel>
                    <TextBlock x:Name='lblTeleFps' Text='실시간 FPS' FontSize='10' Foreground='{DynamicResource FgMuted}'/>
                    <TextBlock x:Name='txtTeleFps' Text='--' FontSize='12' FontWeight='Bold' Foreground='{DynamicResource AccentGreenSoftFg}' Margin='0,2,0,0'/>
                  </StackPanel>
                </Border>
                <Border Background='{DynamicResource BgCardAlt}' BorderBrush='{DynamicResource BdCard}' BorderThickness='1' CornerRadius='8' Padding='8,6' Margin='0,0,6,0'>
                  <StackPanel>
                    <TextBlock x:Name='lblTeleSkip' Text='프레임 스킵' FontSize='10' Foreground='{DynamicResource FgMuted}'/>
                    <TextBlock x:Name='txtTeleSkip' Text='0회' FontSize='12' FontWeight='Bold' Foreground='{DynamicResource FgPrimary}' Margin='0,2,0,0'/>
                  </StackPanel>
                </Border>
                <Border Background='{DynamicResource BgCardAlt}' BorderBrush='{DynamicResource BdCard}' BorderThickness='1' CornerRadius='8' Padding='8,6'>
                  <StackPanel>
                    <TextBlock x:Name='lblTeleTemp' Text='기기 상태' FontSize='10' Foreground='{DynamicResource FgMuted}'/>
                    <TextBlock x:Name='txtTeleTemp' Text='--' FontSize='11.5' FontWeight='Bold' Foreground='{DynamicResource FgPrimary}' Margin='0,2,0,0' TextTrimming='CharacterEllipsis'/>
                  </StackPanel>
                </Border>
              </UniformGrid>
              <TextBlock x:Name='txtTeleTip' Text='미러링을 시작하면 실시간 FPS·스킵·발열과 스터터링 원인을 자동으로 분석합니다.' FontSize='11' Foreground='{DynamicResource FgMuted}' TextTrimming='CharacterEllipsis'/>
            </StackPanel>
          </Border>
        </StackPanel>
      </ScrollViewer>

      <!-- 2. KEY MAPPING PAGE -->
      <ScrollViewer x:Name='pageKeymap' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' Visibility='Collapsed'>
        <StackPanel>
          <Border x:Name='bdKmModeWarning' Background='{DynamicResource AccentGoldSoftBg}' BorderBrush='{DynamicResource AccentGoldSoftBd}' BorderThickness='1' CornerRadius='10' Padding='12,8' Margin='0,0,0,10' Visibility='Collapsed'>
            <StackPanel>
              <TextBlock x:Name='txtKmModeWarning' Text='현재 키보드+마우스 모드가 아닙니다.' FontSize='11.5' Foreground='{DynamicResource AccentGoldSoftFg}' TextWrapping='Wrap'/>
              <CheckBox x:Name='chkGamepadKbAssist' Content='게임패드 모드에서도 키보드 보조 매핑 사용 (실시간 적용 · WASD/마우스 제외)' FontSize='11.5' FontWeight='SemiBold' Foreground='{DynamicResource AccentGreenSoftFg}' Margin='0,6,0,0'/>
            </StackPanel>
          </Border>

          <Border Style='{StaticResource Card}'>
            <StackPanel>
              <StackPanel Orientation='Horizontal' Margin='0,0,0,9'>
                <Border Style='{StaticResource StepBadge}'><TextBlock Text='1' Style='{StaticResource StepNum}'/></Border>
                <TextBlock x:Name='txtKmSec1' Text='키 매핑 프로파일 (무기별 관리 · LD플레이어 .kmp 호환)' Style='{StaticResource SectionTitle}'/>
              </StackPanel>
              <Grid Margin='0,0,0,7'>
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width='*'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='Auto'/>
                </Grid.ColumnDefinitions>
                <ComboBox x:Name='cmbKeyProfiles' Grid.Column='0' Margin='0,0,6,0'/>
                <Button x:Name='btnReloadProfiles' Grid.Column='1' Content='새로고침' Style='{StaticResource SubBtn}' Margin='0,0,5,0'/>
                <Button x:Name='btnImportKmp' Grid.Column='2' Content='LD .kmp 불러오기' Style='{StaticResource SoftGreenBtn}' Margin='0,0,5,0'/>
                <Button x:Name='btnSaveProfile' Grid.Column='3' Content='저장' Style='{StaticResource SubBtn}'/>
              </Grid>
              <WrapPanel>
                <Button x:Name='btnSaveAsProfile' Content='다른 이름으로 저장' Style='{StaticResource SubBtn}' Height='26' Padding='10,2' FontSize='11.5' Margin='0,0,5,0'/>
                <Button x:Name='btnRenameProfile' Content='이름 변경' Style='{StaticResource SubBtn}' Height='26' Padding='10,2' FontSize='11.5' Margin='0,0,5,0'/>
                <Button x:Name='btnDeleteProfile' Content='프로파일 삭제' Style='{StaticResource SoftRedBtn}' Height='26' Padding='10,2' FontSize='11.5' Margin='0,0,8,0'/>
                <Button x:Name='btnExportCode' Content='코드 복사' Style='{StaticResource SoftGoldBtn}' Height='26' Padding='10,2' FontSize='11.5' Margin='0,0,5,0'/>
                <Button x:Name='btnImportCode' Content='코드 불러오기' Style='{StaticResource SoftGoldBtn}' Height='26' Padding='10,2' FontSize='11.5' Margin='0,0,8,0'/>
                <TextBlock x:Name='lblHotkeyHint' Text='게임 중 Ctrl+F1~F9 전환' FontSize='11' Foreground='{DynamicResource FgMuted}' VerticalAlignment='Center'/>
              </WrapPanel>
            </StackPanel>
          </Border>

          <Border Style='{StaticResource Card}'>
            <StackPanel>
              <StackPanel Orientation='Horizontal' Margin='0,0,0,9'>
                <Border Style='{StaticResource StepBadge}'><TextBlock Text='2' Style='{StaticResource StepNum}'/></Border>
                <TextBlock x:Name='txtKmSec2' Text='멀티터치 조작 · 시점 회전 설정' Style='{StaticResource SectionTitle}'/>
              </StackPanel>
              <WrapPanel Margin='2,0,0,8'>
                <CheckBox x:Name='chkKmJoy' Content='WASD + Shift 질주'/>
                <CheckBox x:Name='chkKmCam' Content='마우스 시점 회전'/>
                <CheckBox x:Name='chkKmLeft' Content='좌클릭 공격'/>
                <CheckBox x:Name='chkKmRight' Content='우클릭 보조'/>
                <CheckBox x:Name='chkKmRightWheel' Content='우클릭 휠드래그'/>
                <CheckBox x:Name='chkKmHints' Content='화면 키 힌트' IsChecked='True'/>
                <CheckBox x:Name='chkKmAutoChat' Content='입력칸 클릭 시 채팅바 자동 표시' IsChecked='True'/>
              </WrapPanel>
              <Grid Margin='0,0,0,9'>
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='92'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='*'/>
                  <ColumnDefinition Width='36'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='*'/>
                  <ColumnDefinition Width='36'/>
                </Grid.ColumnDefinitions>
                <TextBlock x:Name='lblCamToggle' Grid.Column='0' Text='시점 토글' Style='{StaticResource FieldLabel}'/>
                <ComboBox x:Name='cmbKmToggleKey' Grid.Column='1' Margin='0,0,10,0'>
                  <ComboBoxItem Content='Alt' Tag='18'/>
                  <ComboBoxItem Content='` (~)' Tag='192'/>
                  <ComboBoxItem Content='Tab' Tag='9'/>
                </ComboBox>
                <TextBlock x:Name='lblSensX' Grid.Column='2' Text='감도 X' Style='{StaticResource FieldLabel}'/>
                <Slider x:Name='sldKmSensX' Grid.Column='3' Minimum='0.1' Maximum='3.0' Value='1.0' TickFrequency='0.05' IsSnapToTickEnabled='True' VerticalAlignment='Center' Margin='0,0,4,0'/>
                <TextBlock x:Name='txtKmSensXVal' Grid.Column='4' Text='1.00' FontSize='11.5' FontWeight='SemiBold' Foreground='{DynamicResource FgPrimary}' VerticalAlignment='Center' Margin='0,0,8,0'/>
                <TextBlock x:Name='lblSensY' Grid.Column='5' Text='감도 Y' Style='{StaticResource FieldLabel}'/>
                <Slider x:Name='sldKmSensY' Grid.Column='6' Minimum='0.1' Maximum='3.0' Value='1.0' TickFrequency='0.05' IsSnapToTickEnabled='True' VerticalAlignment='Center' Margin='0,0,4,0'/>
                <TextBlock x:Name='txtKmSensYVal' Grid.Column='7' Text='1.00' FontSize='11.5' FontWeight='SemiBold' Foreground='{DynamicResource FgPrimary}' VerticalAlignment='Center'/>
              </Grid>
              <Grid Margin='0,0,0,10'>
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='*'/>
                  <ColumnDefinition Width='40'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='*'/>
                  <ColumnDefinition Width='40'/>
                </Grid.ColumnDefinitions>
                <TextBlock x:Name='lblHintOp' Grid.Column='0' Text='힌트 투명도' Style='{StaticResource FieldLabel}'/>
                <Slider x:Name='sldHintOpacity' Grid.Column='1' Minimum='0.25' Maximum='1.0' Value='1.0' TickFrequency='0.05' IsSnapToTickEnabled='True' VerticalAlignment='Center' Margin='0,0,4,0'/>
                <TextBlock x:Name='txtHintOpacityVal' Grid.Column='2' Text='100%' FontSize='11.5' FontWeight='SemiBold' Foreground='{DynamicResource FgPrimary}' VerticalAlignment='Center' Margin='0,0,10,0'/>
                <TextBlock x:Name='lblHintSc' Grid.Column='3' Text='힌트 크기' Style='{StaticResource FieldLabel}'/>
                <Slider x:Name='sldHintScale' Grid.Column='4' Minimum='0.7' Maximum='1.5' Value='1.0' TickFrequency='0.05' IsSnapToTickEnabled='True' VerticalAlignment='Center' Margin='0,0,4,0'/>
                <TextBlock x:Name='txtHintScaleVal' Grid.Column='5' Text='100%' FontSize='11.5' FontWeight='SemiBold' Foreground='{DynamicResource FgPrimary}' VerticalAlignment='Center'/>
              </Grid>
              <StackPanel Orientation='Horizontal'>
                <Button x:Name='btnKmEditOverlay' Content='화면에서 키 배치' Style='{StaticResource SoftGreenBtn}' Height='32' Padding='16,5' Margin='0,0,8,0'/>
                <Button x:Name='btnKmStart' Content='수동 재연결' Style='{StaticResource SubBtn}' Height='32' Padding='12,5' Margin='0,0,6,0'/>
                <Button x:Name='btnKmStop' Content='매핑 일시중지' Style='{StaticResource SoftRedBtn}' Height='32' Padding='12,5' IsEnabled='False'/>
              </StackPanel>
            </StackPanel>
          </Border>

          <Border Style='{StaticResource Card}'>
            <StackPanel>
              <StackPanel Orientation='Horizontal' Margin='0,0,0,8'>
                <Border Style='{StaticResource StepBadge}'><TextBlock Text='3' Style='{StaticResource StepNum}'/></Border>
                <TextBlock x:Name='txtKmSec3' Text='매핑된 액션 키 목록 (누름/홀드 멀티터치 지원)' Style='{StaticResource SectionTitle}'/>
              </StackPanel>
              <ListBox x:Name='lstKmKeys' Height='110' BorderBrush='{DynamicResource BdInput}' BorderThickness='1' Background='{DynamicResource BgInput}' Foreground='{DynamicResource FgPrimary}' FontSize='12' Margin='0,0,0,8'/>
              <Grid>
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width='134'/>
                  <ColumnDefinition Width='*'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='Auto'/>
                </Grid.ColumnDefinitions>
                <TextBox x:Name='txtKmNewKey' Grid.Column='0' IsReadOnly='True' Text='클릭 후 키 누름' Foreground='{DynamicResource FgMuted}' Padding='6,3' Margin='0,0,6,0'/>
                <TextBox x:Name='txtKmNewLabel' Grid.Column='1' Margin='0,0,8,0'/>
                <CheckBox x:Name='chkKmNewWheel' Grid.Column='2' Content='휠 드래그' VerticalAlignment='Center' Margin='0,0,8,0'/>
                <Button x:Name='btnKmAddKey' Grid.Column='3' Content='+ 키 추가' Style='{StaticResource SubBtn}' Margin='0,0,5,0'/>
                <Button x:Name='btnKmDelKey' Grid.Column='4' Content='선택 삭제' Style='{StaticResource SoftRedBtn}'/>
              </Grid>
            </StackPanel>
          </Border>
        </StackPanel>
      </ScrollViewer>

      <!-- 3. QUEST PLANNER PAGE -->
      <Grid x:Name='pageQuest' Visibility='Collapsed'>
        <Grid.RowDefinitions>
          <RowDefinition Height='Auto'/>
          <RowDefinition Height='*'/>
        </Grid.RowDefinitions>
        <Border Grid.Row='0' Style='{StaticResource Card}'>
          <StackPanel>
            <StackPanel Orientation='Horizontal' Margin='0,0,0,8'>
              <Border Style='{StaticResource StepBadge}'><TextBlock Text='1' Style='{StaticResource StepNum}'/></Border>
              <TextBlock x:Name='lblQuestSec1' Text='긴급 퀘스트 수집 ([F7] 왼쪽 목록 일괄 스캔 · [F8] 개별 수집 및 자동 학습)' Style='{StaticResource SectionTitle}'/>
            </StackPanel>
            <Grid Margin='0,0,0,8'>
              <Grid.ColumnDefinitions>
                <ColumnDefinition Width='Auto'/>
                <ColumnDefinition Width='Auto'/>
                <ColumnDefinition Width='Auto'/>
                <ColumnDefinition Width='*'/>
                <ColumnDefinition Width='Auto'/>
                <ColumnDefinition Width='Auto'/>
                <ColumnDefinition Width='Auto'/>
                <ColumnDefinition Width='Auto'/>
              </Grid.ColumnDefinitions>
              <Button x:Name='btnQuestBatchScan' Grid.Column='0' Content='⚡ 목록 일괄 (F7)' Style='{StaticResource SoftGoldBtn}' Margin='0,0,5,0'/>
              <Button x:Name='btnQuestScanOne' Grid.Column='1' Content='+ 개별 (F8)' Style='{StaticResource SoftGreenBtn}' Margin='0,0,5,0'/>
              <Button x:Name='btnQuestUndo' Grid.Column='2' Content='↩ 취소' Style='{StaticResource SubBtn}' Margin='0,0,5,0'/>
              <Border x:Name='bdQuestDaily' Grid.Column='4' Background='{DynamicResource AccentGreenSoftBg}' BorderBrush='{DynamicResource AccentGreenSoftBd}' BorderThickness='1' CornerRadius='7' Padding='8,4' Margin='0,0,4,0' VerticalAlignment='Center' ToolTip='매일 한국시간 오전 5시에 자동 초기화됩니다.'>
                <TextBlock x:Name='txtQuestDaily' Text='오늘 완료: 0건' FontSize='11.5' FontWeight='Bold' Foreground='{DynamicResource AccentGreenSoftFg}'/>
              </Border>
              <Button x:Name='btnQuestResetDaily' Grid.Column='5' Content='리셋' Style='{StaticResource SubBtn}' Padding='7,4' Margin='0,0,6,0'/>
              <Border Grid.Column='6' Background='{DynamicResource AccentGoldSoftBg}' BorderBrush='{DynamicResource AccentGoldSoftBd}' BorderThickness='1' CornerRadius='7' Padding='8,4' Margin='0,0,5,0' VerticalAlignment='Center'>
                <TextBlock x:Name='txtQuestCount' Text='보유: 0 / 10' FontSize='11.5' FontWeight='Bold' Foreground='{DynamicResource AccentGoldSoftFg}'/>
              </Border>
              <Button x:Name='btnQuestClear' Grid.Column='7' Content='비우기' Style='{StaticResource SoftRedBtn}' Padding='9,4'/>
            </Grid>
            <Border Background='{DynamicResource AccentGreenSoftBg}' BorderBrush='{DynamicResource AccentGreenSoftBd}' BorderThickness='1' CornerRadius='8' Padding='10,6'>
              <TextBlock x:Name='txtQuestBanner' Text='게임에서 퀘스트 창을 열고 [F7] 목록 일괄 스캔 또는 [F8] 개별 수집을 누르세요.' FontSize='12' FontWeight='SemiBold' Foreground='{DynamicResource AccentGreenSoftFg}' TextWrapping='Wrap'/>
            </Border>
          </StackPanel>
        </Border>

        <Border Grid.Row='1' Style='{StaticResource Card}' Margin='0'>
          <Grid>
            <Grid.RowDefinitions>
              <RowDefinition Height='Auto'/>
              <RowDefinition Height='*'/>
            </Grid.RowDefinitions>
            <DockPanel Grid.Row='0' Margin='0,0,0,8'>
              <CheckBox x:Name='chkQuestNestFirst' DockPanel.Dock='Right' Content='둥지 퀘스트 먼저 보기' VerticalAlignment='Center' Margin='8,0,0,0' FontWeight='SemiBold' Foreground='{DynamicResource AccentGreenSoftFg}'/>
              <StackPanel Orientation='Horizontal'>
                <Border Style='{StaticResource StepBadge}'><TextBlock Text='2' Style='{StaticResource StepNum}'/></Border>
                <TextBlock x:Name='lblQuestSec2' Text='동시 클리어 추천 조합 (클리어한 조합의 [✓ 완료]를 눌러 비우세요)' Style='{StaticResource SectionTitle}'/>
              </StackPanel>
            </DockPanel>
            <ScrollViewer Grid.Row='1' VerticalScrollBarVisibility='Auto'>
              <StackPanel x:Name='pnlQuestPlans'/>
            </ScrollViewer>
          </Grid>
        </Border>
      </Grid>

      <!-- 4. MONSTER CODEX PAGE -->
      <Grid x:Name='pageCodex' Visibility='Collapsed'>
        <Grid.RowDefinitions>
          <RowDefinition Height='Auto'/>
          <RowDefinition Height='*'/>
        </Grid.RowDefinitions>
        <Border Grid.Row='0' Style='{StaticResource Card}'>
          <StackPanel>
            <StackPanel Orientation='Horizontal' Margin='0,0,0,9'>
              <Border Style='{StaticResource StepBadge}'><TextBlock Text='📖' FontSize='10' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
              <TextBlock x:Name='lblCodexTitle' Text='몬스터 도감 · 약점 속성 &amp; 서식지 검색 (39종 · 4개 위키 교차 검증)' Style='{StaticResource SectionTitle}'/>
            </StackPanel>
            <Grid>
              <Grid.ColumnDefinitions>
                <ColumnDefinition Width='*'/>
                <ColumnDefinition Width='132'/>
                <ColumnDefinition Width='118'/>
                <ColumnDefinition Width='122'/>
              </Grid.ColumnDefinitions>
              <Grid Grid.Column='0' Margin='0,0,8,0'>
                <TextBox x:Name='txtCodexSearch'/>
                <TextBlock x:Name='txtCodexSearchHint' Text='몬스터 이름 검색 (예: 안쟈나프, 디아블로스, 융광종...)' FontSize='11.5' Foreground='{DynamicResource FgHint}' IsHitTestVisible='False' VerticalAlignment='Center' Margin='9,0,0,0'/>
              </Grid>
              <ComboBox x:Name='cmbCodexRegion' Grid.Column='1' Margin='0,0,8,0'>
                <ComboBoxItem Content='전체 지역' Tag='' IsSelected='True'/>
                <ComboBoxItem Content='거목의 벌판' Tag='거목의 벌판'/>
                <ComboBoxItem Content='열사 평원' Tag='열사 평원'/>
                <ComboBoxItem Content='부패의 심연' Tag='부패의 심연'/>
                <ComboBoxItem Content='찬란한 군도' Tag='찬란한 군도'/>
              </ComboBox>
              <ComboBox x:Name='cmbCodexElement' Grid.Column='2' Margin='0,0,8,0'>
                <ComboBoxItem Content='전체 약점' Tag='' IsSelected='True'/>
                <ComboBoxItem Content='🔥 불 약점' Tag='불'/>
                <ComboBoxItem Content='💧 물 약점' Tag='물'/>
                <ComboBoxItem Content='⚡ 번개 약점' Tag='번개'/>
                <ComboBoxItem Content='❄️ 얼음 약점' Tag='얼음'/>
                <ComboBoxItem Content='🐉 용 약점' Tag='용'/>
              </ComboBox>
              <ComboBox x:Name='cmbCodexSpecies' Grid.Column='3'>
                <ComboBoxItem Content='전체 종족' Tag='' IsSelected='True'/>
                <ComboBoxItem Content='아룡종' Tag='아룡종'/>
                <ComboBoxItem Content='조룡종' Tag='조룡종'/>
                <ComboBoxItem Content='어룡종' Tag='어룡종'/>
                <ComboBoxItem Content='수룡종' Tag='수룡종'/>
                <ComboBoxItem Content='비룡종' Tag='비룡종'/>
                <ComboBoxItem Content='고룡종' Tag='고룡종'/>
                <ComboBoxItem Content='융광종만' Tag='융광종'/>
              </ComboBox>
            </Grid>
          </StackPanel>
        </Border>
        <Border Grid.Row='1' Style='{StaticResource Card}' Margin='0'>
          <ScrollViewer VerticalScrollBarVisibility='Auto'>
            <StackPanel x:Name='pnlCodexList'/>
          </ScrollViewer>
        </Border>
      </Grid>

      <!-- 5. ADVANCED SETTINGS PAGE -->
      <ScrollViewer x:Name='pageAdvanced' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' Visibility='Collapsed'>
        <StackPanel>
          <!-- Video & Performance -->
          <Border Style='{StaticResource Card}'>
            <StackPanel>
              <StackPanel Orientation='Horizontal' Margin='0,0,0,9'>
                <Border Style='{StaticResource StepBadge}'><TextBlock Text='1' Style='{StaticResource StepNum}'/></Border>
                <TextBlock x:Name='txtSec2Title' Text='영상 · 성능 세부 설정' Style='{StaticResource SectionTitle}'/>
              </StackPanel>
              <Grid Margin='0,0,0,7'>
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='134'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='50'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='104'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='84'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='*'/>
                </Grid.ColumnDefinitions>
                <TextBlock x:Name='lblCodec' Grid.Column='0' Text='코덱' Style='{StaticResource FieldLabel}' Margin='0,0,5,0'/>
                <ComboBox x:Name='cmbCodec' Grid.Column='1' Margin='0,0,6,0'>
                  <ComboBoxItem Content='h264 (안정/저지연)' Tag='h264'/>
                  <ComboBoxItem Content='h265 (고화질)' Tag='h265'/>
                  <ComboBoxItem Content='av1' Tag='av1'/>
                </ComboBox>
                <TextBlock Grid.Column='2' Text='Mbps' Style='{StaticResource FieldLabel}' Margin='0,0,5,0'/>
                <TextBox x:Name='txtBitrate' Grid.Column='3' Padding='4,2' HorizontalContentAlignment='Center' Margin='0,0,6,0' Text='20'/>
                <TextBlock x:Name='lblMaxSize' Grid.Column='4' Text='최대크기' Style='{StaticResource FieldLabel}' Margin='0,0,5,0'/>
                <ComboBox x:Name='cmbMaxSize' Grid.Column='5' Margin='0,0,6,0' IsEditable='True'>
                  <ComboBoxItem Content='0 (제한없음)' Tag='0'/>
                  <ComboBoxItem Content='1920' Tag='1920'/>
                  <ComboBoxItem Content='1600' Tag='1600'/>
                  <ComboBoxItem Content='1280' Tag='1280'/>
                </ComboBox>
                <TextBlock Grid.Column='6' Text='FPS' Style='{StaticResource FieldLabel}' Margin='0,0,5,0'/>
                <ComboBox x:Name='cmbMaxFps' Grid.Column='7' Margin='0,0,6,0' IsEditable='True'>
                  <ComboBoxItem Content='0 (자동)' Tag='0'/>
                  <ComboBoxItem Content='60' Tag='60'/>
                  <ComboBoxItem Content='120' Tag='120'/>
                </ComboBox>
                <TextBlock x:Name='lblRenderer' Grid.Column='8' Text='렌더러' Style='{StaticResource FieldLabel}' Margin='0,0,5,0'/>
                <ComboBox x:Name='cmbRenderer' Grid.Column='9'>
                  <ComboBoxItem Content='자동 (D3D11)' Tag='auto'/>
                  <ComboBoxItem Content='D3D11 강제' Tag='direct3d11'/>
                  <ComboBoxItem Content='OpenGL' Tag='opengl'/>
                </ComboBox>
              </Grid>
              <Grid Margin='0,0,0,8'>
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='*'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='124'/>
                </Grid.ColumnDefinitions>
                <TextBlock x:Name='lblVideoEncoder' Grid.Column='0' Text='인코더' Style='{StaticResource FieldLabel}'/>
                <ComboBox x:Name='cmbVideoEncoder' Grid.Column='1' IsEditable='True' Margin='0,0,6,0'>
                  <ComboBoxItem Content='자동 (기본)' Tag=''/>
                </ComboBox>
                <Button x:Name='btnListEncoders' Grid.Column='2' Content='인코더 조회' Style='{StaticResource SubBtn}' Margin='0,0,10,0'/>
                <TextBlock x:Name='lblVideoBuffer' Grid.Column='3' Text='영상 버퍼' Style='{StaticResource FieldLabel}'/>
                <ComboBox x:Name='cmbVideoBuffer' Grid.Column='4' IsEditable='True'>
                  <ComboBoxItem Content='0 (자동)' Tag='0'/>
                  <ComboBoxItem Content='16 ms (1프레임)' Tag='16'/>
                  <ComboBoxItem Content='25 ms (스무딩)' Tag='25'/>
                  <ComboBoxItem Content='30 ms' Tag='30'/>
                  <ComboBoxItem Content='50 ms' Tag='50'/>
                  <ComboBoxItem Content='80 ms' Tag='80'/>
                  <ComboBoxItem Content='120 ms' Tag='120'/>
                </ComboBox>
              </Grid>
              <Grid Margin='0,0,0,9'>
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='160'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='148'/>
                  <ColumnDefinition Width='*'/>
                </Grid.ColumnDefinitions>
                <TextBlock x:Name='lblHwDec' Grid.Column='0' Text='디코더' Style='{StaticResource FieldLabel}'/>
                <ComboBox x:Name='cmbHwDec' Grid.Column='1' Margin='0,0,12,0'>
                  <ComboBoxItem Content='자동 (기본)' Tag='auto'/>
                  <ComboBoxItem Content='D3D11VA (GPU)' Tag='d3d11va'/>
                  <ComboBoxItem Content='소프트웨어 (CPU)' Tag='disabled'/>
                </ComboBox>
                <TextBlock x:Name='lblVsync' Grid.Column='2' Text='수직동기' Style='{StaticResource FieldLabel}'/>
                <ComboBox x:Name='cmbVsync' Grid.Column='3'>
                  <ComboBoxItem Content='자동' Tag='auto'/>
                  <ComboBoxItem Content='끄기 (최저지연)' Tag='0'/>
                  <ComboBoxItem Content='켜기 (부드러움)' Tag='1'/>
                </ComboBox>
              </Grid>
              <WrapPanel Margin='2,0,0,2'>
                <CheckBox x:Name='chkStayAwake' Content='절전 방지 (-w)'/>
                <CheckBox x:Name='chkLowLatency' Content='저지연 인코딩'/>
                <CheckBox x:Name='chkRawAudio' Content='무압축 오디오 (Raw PCM · USB)'/>
                <CheckBox x:Name='chkNoAudio' Content='소리 끄기'/>
                <CheckBox x:Name='chkPrintFps' Content='실시간 FPS 표시 (제목표시줄)'/>
              </WrapPanel>
            </StackPanel>
          </Border>

          <!-- Virtual Display & App Launch -->
          <Border Style='{StaticResource Card}'>
            <StackPanel>
              <StackPanel Orientation='Horizontal' Margin='0,0,0,9'>
                <Border Style='{StaticResource StepBadge}'><TextBlock Text='2' Style='{StaticResource StepNum}'/></Border>
                <TextBlock x:Name='txtSec3Title' Text='가상 디스플레이 · 앱 바로 실행' Style='{StaticResource SectionTitle}'/>
              </StackPanel>
              <Grid Margin='0,0,0,8'>
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='170'/>
                  <ColumnDefinition Width='*'/>
                </Grid.ColumnDefinitions>
                <CheckBox x:Name='chkVirtualDisplay' Grid.Column='0' Content='가상 디스플레이 사용' VerticalAlignment='Center' Margin='0,0,10,0'/>
                <ComboBox x:Name='cmbVdSpec' Grid.Column='1' IsEditable='True' Margin='0,0,14,0'>
                  <ComboBoxItem Content='1280x720/187'/>
                  <ComboBoxItem Content='1600x900/233'/>
                  <ComboBoxItem Content='1920x1080/280'/>
                  <ComboBoxItem Content='2560x1440/373'/>
                  <ComboBoxItem Content='2560x1080/280'/>
                  <ComboBoxItem Content='3440x1440/373'/>
                </ComboBox>
                <CheckBox x:Name='chkNoVdDecorations' Grid.Column='2' Content='DeX / 시스템 UI 건너뛰기' VerticalAlignment='Center' Margin='0'/>
              </Grid>
              <Grid Margin='0,0,0,8'>
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='155'/>
                  <ColumnDefinition Width='*'/>
                  <ColumnDefinition Width='Auto'/>
                </Grid.ColumnDefinitions>
                <TextBlock x:Name='lblApp' Grid.Column='0' Text='실행 앱' Style='{StaticResource FieldLabel}'/>
                <Grid Grid.Column='1' Margin='0,0,6,0'>
                  <TextBox x:Name='txtAppSearch'/>
                  <TextBlock x:Name='txtAppSearchHint' Text='앱 검색...' FontSize='11.5' Foreground='{DynamicResource FgHint}' IsHitTestVisible='False' VerticalAlignment='Center' Margin='9,0,0,0'/>
                </Grid>
                <ComboBox x:Name='cmbApps' Grid.Column='2' Margin='0,0,6,0'/>
                <Button x:Name='btnRefreshApps' Grid.Column='3' Content='앱 불러오기' Style='{StaticResource SubBtn}'/>
              </Grid>
              <Grid>
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='*'/>
                </Grid.ColumnDefinitions>
                <TextBlock x:Name='lblExtraArgs' Grid.Column='0' Text='scrcpy 추가 옵션' Style='{StaticResource FieldLabel}'/>
                <Grid Grid.Column='1'>
                  <TextBox x:Name='txtExtraArgs'/>
                  <TextBlock x:Name='txtExtraArgsHint' Text='순정 scrcpy 옵션 직접 추가 (예: --window-borderless --shortcut-mod=lctrl)' FontSize='11' Foreground='{DynamicResource FgHint}' IsHitTestVisible='False' VerticalAlignment='Center' Margin='9,0,0,0'/>
                </Grid>
              </Grid>
            </StackPanel>
          </Border>

          <!-- Wireless Pairing & Storage & Help -->
          <Border Style='{StaticResource Card}'>
            <StackPanel>
              <StackPanel Orientation='Horizontal' Margin='0,0,0,9'>
                <Border Style='{StaticResource StepBadge}'><TextBlock Text='3' Style='{StaticResource StepNum}'/></Border>
                <TextBlock x:Name='lblAdvSec3' Text='수동 무선 연결 · 저장 폴더 · 도움말' Style='{StaticResource SectionTitle}'/>
              </StackPanel>
              <Grid Margin='0,0,0,6'>
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width='142'/>
                  <ColumnDefinition Width='*'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='90'/>
                  <ColumnDefinition Width='Auto'/>
                </Grid.ColumnDefinitions>
                <TextBlock x:Name='lblPairAddr' Grid.Column='0' Text='① 페어링 IP:포트' Style='{StaticResource FieldLabel}'/>
                <TextBox x:Name='txtPairAddr' Grid.Column='1' Margin='0,0,8,0'/>
                <TextBlock x:Name='lblPairCode' Grid.Column='2' Text='6자리 코드' Style='{StaticResource FieldLabel}'/>
                <TextBox x:Name='txtPairCode' Grid.Column='3' Margin='0,0,8,0'/>
                <Button x:Name='btnPair' Grid.Column='4' Content='페어링' Style='{StaticResource SubBtn}' Width='76'/>
              </Grid>
              <Grid Margin='0,0,0,10'>
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width='142'/>
                  <ColumnDefinition Width='*'/>
                  <ColumnDefinition Width='Auto'/>
                </Grid.ColumnDefinitions>
                <TextBlock x:Name='lblWifiAddr' Grid.Column='0' Text='② 무선 디버깅 IP:포트' Style='{StaticResource FieldLabel}'/>
                <TextBox x:Name='txtWifiAddr' Grid.Column='1' Margin='0,0,8,0'/>
                <Button x:Name='btnWifiConnect' Grid.Column='2' Content='무선 연결' Style='{StaticResource SoftGreenBtn}' Width='76'/>
              </Grid>
              <Grid Margin='0,0,0,10'>
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='*'/>
                  <ColumnDefinition Width='Auto'/>
                  <ColumnDefinition Width='Auto'/>
                </Grid.ColumnDefinitions>
                <TextBlock x:Name='lblRecFolder' Grid.Column='0' Text='캡처 · 녹화 폴더' Style='{StaticResource FieldLabel}'/>
                <TextBox x:Name='txtRecordFolder' Grid.Column='1' IsReadOnly='True' Padding='8,2' Background='{DynamicResource BgInputReadonly}' Foreground='{DynamicResource FgMuted}' Margin='0,0,6,0'/>
                <Button x:Name='btnBrowseRecord' Grid.Column='2' Content='폴더 선택' Style='{StaticResource SubBtn}' Margin='0,0,5,0'/>
                <Button x:Name='btnOpenRecord' Grid.Column='3' Content='폴더 열기' Style='{StaticResource SubBtn}'/>
              </Grid>
              <WrapPanel>
                <Button x:Name='btnSelectFolder' Content='scrcpy 폴더 변경' Style='{StaticResource SubBtn}' Margin='0,0,6,0'/>
                <Button x:Name='btnSetupGuide' Content='연결 방법' Style='{StaticResource SubBtn}' Margin='0,0,6,0'/>
                <Button x:Name='btnShortcuts' Content='단축키 안내' Style='{StaticResource SubBtn}' Margin='0,0,6,0'/>
                <Button x:Name='btnCopyCmd' Content='실행 명령어 복사' Style='{StaticResource SubBtn}'/>
              </WrapPanel>
            </StackPanel>
          </Border>
        </StackPanel>
      </ScrollViewer>
    </Grid>

    <!-- DYNAMIC OPTION GUIDE BAR -->
    <Border Grid.Row='1' Background='{DynamicResource BgSubtle}' BorderBrush='{DynamicResource BdCard}' BorderThickness='1' CornerRadius='8' Padding='10,6' Margin='0,6,0,8'>
      <DockPanel>
        <Border Background='{DynamicResource AccentGreenBg}' CornerRadius='4' Padding='6,1.5' Margin='0,0,8,0' VerticalAlignment='Center' DockPanel.Dock='Left'>
          <TextBlock x:Name='txtGuideTitle' Text='옵션 가이드' FontSize='10.5' FontWeight='Bold' Foreground='#FFFDF8'/>
        </Border>
        <TextBlock x:Name='txtGuideBody' Text='각 옵션 위에 마우스를 올리면 설명이 표시됩니다.' FontSize='11.5' Foreground='{DynamicResource FgBody}' VerticalAlignment='Center' TextTrimming='CharacterEllipsis'/>
      </DockPanel>
    </Border>

    <!-- BOTTOM FIXED LAUNCH & ACTION BAR -->
    <Grid Grid.Row='2'>
      <Grid.ColumnDefinitions>
        <ColumnDefinition Width='*'/>
        <ColumnDefinition Width='Auto'/>
        <ColumnDefinition Width='Auto'/>
        <ColumnDefinition Width='Auto'/>
        <ColumnDefinition Width='Auto'/>
        <ColumnDefinition Width='Auto'/>
        <ColumnDefinition Width='Auto'/>
      </Grid.ColumnDefinitions>
      <Button x:Name='btnStart' Grid.Column='0' Content='▶  몬헌 아웃랜더스 실행' Style='{StaticResource PrimaryBtn}' Margin='0,0,6,0'/>
      <Button x:Name='btnStop' Grid.Column='1' Content='■ 중지' Style='{StaticResource DangerBtn}' Margin='0,0,6,0' IsEnabled='False'/>
      <Button x:Name='btnScreenOff' Grid.Column='2' Content='🌙 폰 끄기' Style='{StaticResource ActionSubBtn}' Margin='0,0,5,0' IsEnabled='False'/>
      <Button x:Name='btnScreenshot' Grid.Column='3' Content='📷 스샷 (F12)' Style='{StaticResource ActionSubBtn}' Margin='0,0,5,0'/>
      <Button x:Name='btnRecordToggle' Grid.Column='4' Content='● 녹화' Style='{StaticResource ActionSubBtn}' Margin='0,0,5,0'/>
      <Button x:Name='btnBottomOpenFolder' Grid.Column='5' Content='📁 폴더' Style='{StaticResource ActionSubBtn}' Margin='0,0,5,0'/>
      <Button x:Name='btnToggleLog' Grid.Column='6' Content='📋 로그' Style='{StaticResource ActionSubBtn}'/>
    </Grid>

    <!-- COLLAPSIBLE LOG DRAWER -->
    <Border x:Name='bdLogDrawer' Grid.Row='3' Background='{DynamicResource LogDrawerBg}' CornerRadius='10' Padding='10,8' Margin='0,8,0,0' Height='130' Visibility='Collapsed'>
      <Grid>
        <Grid.RowDefinitions>
          <RowDefinition Height='Auto'/>
          <RowDefinition Height='*'/>
        </Grid.RowDefinitions>
        <Grid Grid.Row='0' Margin='2,0,2,5'>
          <Grid.ColumnDefinitions>
            <ColumnDefinition Width='*'/>
            <ColumnDefinition Width='Auto'/>
            <ColumnDefinition Width='Auto'/>
          </Grid.ColumnDefinitions>
          <TextBlock x:Name='lblLog' Grid.Column='0' Text='실시간 로그' FontSize='11' FontWeight='SemiBold' Foreground='#A7C4B0' VerticalAlignment='Center'/>
          <Border x:Name='bdFpsBadge' Grid.Column='1' Background='#26332B' BorderBrush='#3E5246' BorderThickness='1' CornerRadius='10' Padding='8,1.5' Margin='0,0,6,0' VerticalAlignment='Center' Visibility='Collapsed'>
            <TextBlock x:Name='txtFpsBadge' Text='FPS: --' FontSize='10.5' FontWeight='Bold' Foreground='#4ADE80'/>
          </Border>
          <Button x:Name='btnClearLog' Grid.Column='2' Content='지우기' Style='{StaticResource DarkGhostBtn}'/>
        </Grid>
        <TextBox x:Name='txtLog'
                 Grid.Row='1'
                 IsReadOnly='True'
                 Background='Transparent'
                 Foreground='#E6EFE9'
                 BorderThickness='0'
                 Height='Auto'
                 Padding='0'
                 FontFamily='Consolas, Malgun Gothic'
                 FontSize='11'
                 TextWrapping='Wrap'
                 VerticalContentAlignment='Top'
                 VerticalScrollBarVisibility='Auto'
                 AcceptsReturn='True'>
          <TextBox.Template>
            <ControlTemplate TargetType='TextBox'>
              <ScrollViewer x:Name='PART_ContentHost'/>
            </ControlTemplate>
          </TextBox.Template>
        </TextBox>
      </Grid>
    </Border>
  </Grid>
</Grid>";

            return (UIElement)XamlReader.Parse(xaml);
        }
    }
}
