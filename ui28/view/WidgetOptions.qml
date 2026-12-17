import QtQuick
import QtQuick.Window
import QtQuick.Controls.Basic
import QtQuick.Layouts

ApplicationWindow {
    id: win
    required property var desk
    property var card: ({})
    visible: false
    flags:Qt.Dialog
    title:qsTr("Параметры виджета")
    width:430
    height:500
    color:"#152533"
    palette.windowText:"#eff5fa"
    palette.text:"#eff5fa"
    palette.buttonText:"#eff5fa"
    palette.button:"#294354"
    palette.base:"#182d3b"
    function openFor(c) {
        card=c
        const s=c.appearance
        titleField.text=s.title||""
        theme.currentIndex=Math.max(0,theme.model.findIndex(t=>t.id===s.themeId))
        accent.text=s.accent||""
        surface.text=s.background||""
        fontName.text=s.fontFamily||""
        alpha.value=s.opacity
        radiusField.value=s.cornerRadius
        scaleField.value=s.textScale
        glow.checked=s.glow
        motion.checked=s.animations
        heading.checked=s.showTitle
        actions.checked=s.showControls
        show()
        requestActivate()
    }
    ColumnLayout {
        anchors.fill:parent
        anchors.margins:16
        spacing:8
        GridLayout {
            columns:2
            Layout.fillWidth:true
            Label{text:qsTr("Заголовок")}
            GlassField {id:titleField;Layout.fillWidth:true;maximumLength:80}
            Label{text:qsTr("Тема")}
            GlassChoice {id:theme;Layout.fillWidth:true;model:[{id:"",name:qsTr("По умолчанию")}].concat(core.state.themes||[]);textRole:"name"}
            Label{text:qsTr("Акцент")}
            GlassField {id:accent;Layout.fillWidth:true;placeholderText:"#83ADFF";validator:RegularExpressionValidator{regularExpression:/^(#[0-9a-fA-F]{6})?$/}}
            Label{text:qsTr("Фон")}
            GlassField {id:surface;Layout.fillWidth:true;placeholderText:"#131923";validator:RegularExpressionValidator{regularExpression:/^(#[0-9a-fA-F]{6})?$/}}
            Label{text:qsTr("Шрифт")}
            GlassField {id:fontName;Layout.fillWidth:true;maximumLength:80}
            Label{text:qsTr("Размер текста, %")}
            SpinBox{id:scaleField;from:75;to:150}
            Label{text:qsTr("Непрозрачность, %")}
            SpinBox{id:alpha;from:15;to:100}
            Label{text:qsTr("Скругление")}
            SpinBox{id:radiusField;from:0;to:36}
        }
        Flow {
            Layout.fillWidth:true
            Layout.preferredHeight:childrenRect.height
            CheckBox{id:glow;text:qsTr("Свечение")}
            CheckBox{id:motion;text:qsTr("Анимации")}
            CheckBox{id:heading;text:qsTr("Заголовок")}
            CheckBox{id:actions;text:qsTr("Кнопки")}
        }
        Item{Layout.fillHeight:true}
        RowLayout {
            Layout.alignment:Qt.AlignRight
            GlassButton {text:qsTr("Отмена");onClicked:win.hide()}
            GlassButton {
                text:qsTr("Сохранить")
                enabled:core.online && accent.acceptableInput && surface.acceptableInput
                onClicked:{
                    const values={title:titleField.text,themeId:theme.model[theme.currentIndex].id,accent:accent.text,background:surface.text,
                        fontFamily:fontName.text,textScale:scaleField.value,opacity:alpha.value,cornerRadius:radiusField.value,
                        glow:glow.checked,animations:motion.checked,showTitle:heading.checked,showControls:actions.checked}
                    win.desk.change("appearance",win.card,{values:values})
                    win.hide()
                }
            }
        }
    }
    Shortcut {sequence:"Esc";onActivated:win.hide()}
}
