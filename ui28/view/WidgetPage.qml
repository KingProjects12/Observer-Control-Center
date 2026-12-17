import QtQuick
import QtQuick.Controls.Basic
import QtQuick.Layouts

ColumnLayout {
    id: page
    required property var desk
    readonly property var layout: desk.layout
    readonly property bool editing: !!layout.editing
    readonly property var cards: desk.cards
    readonly property string currentKind: desk.kinds[gallery.currentIndex] || "Routers"
    readonly property var sizes: desk.sizes
    readonly property var selected: cards.find(c=>c.id===selectedId)
    property string selectedId:""

    RowLayout {
        Layout.fillWidth:true
        Label {
            text:page.editing?qsTr("Изменения видны в макете до сохранения."):qsTr("Размещено карточек: ")+page.cards.length
            color:"#c5dfed"
            Layout.fillWidth:true
            elide:Text.ElideRight
        }
        GlassButton {text:qsTr("Обновить раскладку"); visible:!page.editing; onClicked:page.desk.reload()}
        GlassButton {text:qsTr("Изменить раскладку"); visible:!page.editing; enabled:core.online && !page.layout.issue; onClicked:page.desk.change("begin")}
        GlassButton {text:qsTr("Очистить");visible:page.editing;onClicked:page.desk.change("clear")}
        GlassButton {text:qsTr("Отмена");visible:page.editing;onClicked:page.desk.change("discard")}
        GlassButton {text:qsTr("Готово");visible:page.editing;enabled:core.online;onClicked:page.desk.change("commit")}
    }
    Label {visible:!!page.layout.issue;Layout.fillWidth:true;wrapMode:Text.Wrap;color:"#ffd8a9";text:page.layout.issue||""}
    Flow {
        visible:page.editing
        spacing:5
        Layout.fillWidth:true
        Layout.preferredHeight:childrenRect.height
        GlassChoice {
            id:gallery
            width:172
            Accessible.name:qsTr("Галерея виджетов")
            model:page.desk.kinds.map(k=>page.desk.names[k])
        }
        GlassChoice {
            id:sizeChoice
            width:92
            Accessible.name:qsTr("Размер карточки")
            model:page.sizes.map(v=>v[0]+" × "+v[1])
            currentIndex:1
        }
        GlassButton {
            text:qsTr("Добавить виджет")
            onClicked:{
                const size=page.sizes[sizeChoice.currentIndex]
                page.desk.change("add",null,{kind:page.currentKind,columns:size[0],rows:size[1]})
            }
        }
        CheckBox {
            text:qsTr("В островке")
            checked:(page.layout.island||{})[page.currentKind]!==false
            onClicked:page.desk.change("island",null,{kind:page.currentKind,enabled:checked})
        }
        GlassChoice {
            width:161
            Accessible.name:qsTr("Где показывать панель")
            property var values:["Main","Widget","Both","Hidden"]
            model:[qsTr("В приложении"),qsTr("В виджете"),qsTr("Везде"),qsTr("Скрыть панель")]
            currentIndex:values.indexOf((page.layout.panels||{})[page.currentKind]||"Main")
            onActivated:i=>page.desk.change("panel",null,{kind:page.currentKind,placement:values[i]})
        }
    }
    Item {
        id: viewport
        Layout.fillWidth:true
        Layout.fillHeight:true
        readonly property real cell:Math.min(width/page.desk.columns,height/page.desk.rows)
        Item {
            id: preview
            anchors.centerIn:parent
            width:page.desk.columns*viewport.cell
            height:page.desk.rows*viewport.cell
            Repeater {
                model:page.desk.rows*page.desk.columns
                Rectangle {
                    required property int index
                    x:(index%page.desk.columns)*viewport.cell+1
                    y:Math.floor(index/page.desk.columns)*viewport.cell+1
                    width:Math.max(1,viewport.cell-2)
                    height:width
                    radius:4
                    color:"#202e5665"
                    border.color:"#464a7a8a"
                }
            }
            Repeater {
                model:page.cards
                Rectangle {
                    id:tile
                    required property var modelData
                    property var card:modelData
                    x:card.column*viewport.cell+1
                    y:card.row*viewport.cell+1
                    width:card.columns*2*viewport.cell-2
                    height:card.rows*2*viewport.cell-2
                    radius:6
                    color:"#214959"
                    border.color:page.selectedId===card.id?"#a8ffd8":"#87bad3"
                    z:grab.drag.active?2:1
                    Label {
                        anchors.fill:parent
                        anchors.margins:4
                        verticalAlignment:Text.AlignVCenter
                        color:"white"
                        text:tile.card.appearance.title||page.desk.names[tile.card.kind]
                        elide:Text.ElideRight
                    }
                    MouseArea {
                        id:grab
                        anchors.fill:parent
                        enabled:page.editing
                        acceptedButtons:Qt.LeftButton|Qt.RightButton
                        drag.target:tile.card.locked?null:tile
                        onPressed:e=>{
                            page.selectedId=tile.card.id
                            if(e.button===Qt.RightButton)options.popup()
                        }
                        onReleased:e=>{
                            if(e.button===Qt.LeftButton && drag.active)
                                page.desk.change("move",tile.card,{x:(tile.x-1)/viewport.cell,y:(tile.y-1)/viewport.cell})
                        }
                    }
                    Menu {
                        id:options
                        MenuItem {text:qsTr("Настроить…");onTriggered:config.openFor(tile.card)}
                        MenuItem {text:qsTr("Закрепить / открепить");onTriggered:page.desk.change("lock",tile.card)}
                        MenuItem {text:qsTr("Удалить виджет");onTriggered:page.desk.change("remove",tile.card)}
                    }
                }
            }
        }
    }
    RowLayout {
        Layout.fillWidth:true
        visible:page.editing
        Label {Layout.fillWidth:true;text:page.selected?page.desk.names[page.selected.kind]:qsTr("Выберите карточку на сетке");elide:Text.ElideRight}
        GlassButton {text:qsTr("Настроить…");enabled:!!page.selected;onClicked:config.openFor(page.selected)}
        GlassButton {
            text:qsTr("Применить размер")
            enabled:!!page.selected && !page.selected.locked
            onClicked:{
                const size=page.sizes[sizeChoice.currentIndex]
                page.desk.change("size",page.selected,{columns:size[0],rows:size[1]})
            }
        }
    }
    WidgetOptions {id:config;desk:page.desk;transientParent:page.desk.main}
}
