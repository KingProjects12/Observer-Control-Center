import QtQuick
import QtQuick.Window
import QtQuick.Controls.Basic
import QtQuick.Layouts
import QtQuick.Dialogs

ApplicationWindow {
    id: root
    width: Math.min(1120, Screen.desktopAvailableWidth-24)
    height: Math.min(742, Screen.desktopAvailableHeight-52)
    minimumWidth: 620; minimumHeight: 450; visible: true
    color: "#101d2e"
    property int page: 0
    property bool expanded: false
    property bool showMetrics: true
    property string exportView: "csv"
    readonly property var pages: ["Роутеры","Отчёты","Фильтры","Журнал","Сбор данных","Соединения","Анализ и TCP","TOP трафика",
        "Виджеты рабочего стола","Проблемы","Обновления","Настройки","Справка"]
    readonly property var dataState: core.state || ({})
    readonly property var rows: dataState.routers || []
    readonly property var op: dataState.activity || ({})
    readonly property var result: dataState.receipt || ({})
    readonly property var theme: (dataState.themes||[]).find(t=>t.id===(dataState.settings||{}).theme) || ({})
    readonly property bool busy: op.state === "running"
    readonly property string operationName: ({"export.csv":"Копирование CSV","export.analysis":"Экспорт CSV и XLSX",
        "analysis.run":"Анализ CSV","analysis.compare":"Сравнение периодов","analysis.tcp":"Проверка TCP",
        "collection.nat":"Сбор NAT","collection.retry":"Повторный сбор","collection.traffic":"Сбор трафика",
        "router.probe":"Проверка роутера","flow.import":"Импорт потоков","updates.check":"Проверка обновлений"})[op.command] || ""
    readonly property bool exporting: busy && (op.command === "export.csv" || op.command === "export.analysis")
    readonly property int pad: width<850 ? 18 : 32
    readonly property string routerLabel: rows.length ? "Роутеров в отчёте: "+rows.length : "Сбор ещё не запускался"
    readonly property string details: rows.length ? rows.map(r=>r.name+" · "+r.status).join("   /   ") : "В последнем отчёте нет статусов роутеров."
    title: "Observer 2.8 — "+pages[page]+(expanded?" · Состояние":"")
    font.family:"Segoe UI"
    palette.windowText:"#eef4f9";palette.text:"#eef4f9";palette.buttonText:"#ddecf1"
    palette.button:theme.field||"#263f50";palette.base:theme.bg||"#132736";palette.highlight:theme.stroke||"#38786e";palette.highlightedText:"#ffffff"
    function navigate(i){
        if (desktop.layout.editing && i!==8) {
            layoutPrompt.open()
            return
        }
        page=i
        expanded=false
    }
    function restore(i) {
        compact.hide()
        navigate(i)
        show()
        raise()
        requestActivate()
    }
    function startCollection() {
        restore(4)
        if (!busy && collection.readyForNat()) collection.launch("collection.nat")
    }
    DesktopWidgets {id:desktop; main:root}
    CompactIsland {id:compact; main:root}
    function pathPart(p){return p ? p.split(/[\\/]/).pop() : ""}

    component Txt: Text { Accessible.role: Accessible.StaticText; Accessible.name: text; textFormat:Text.PlainText; color:"#e9f2f7";font.family:"Segoe UI";font.pixelSize:14;wrapMode:Text.Wrap }
    function showPanel(kind) {
        const layout=desktop.layout
        const placement=(layout.panels||{})[kind]
        if (placement==="Hidden") return false
        return placement!=="Widget" || !(layout.cards||[]).some(c=>c.kind===kind && c.column+2*c.columns<=desktop.columns && c.row+2*c.rows<=desktop.rows)
    }
    function saveCopy(view) {
        exportView=view
        saveCsv.open()
    }
    component Action: Button {
        id: act; focusPolicy: Qt.StrongFocus
        background: Rectangle {radius:9;color:act.down?"#355f67":act.hovered?"#2c5160":"#223d4d";border.width:1;border.color:act.visualFocus?"#9df6d7":"#466477"}
        contentItem: Text {text:act.text;color:act.enabled?"#e1f4f5":"#879da7";font:act.font;horizontalAlignment:Text.AlignHCenter;verticalAlignment:Text.AlignVCenter}
        leftPadding:13;rightPadding:13;topPadding:8;bottomPadding:8
    }

    Rectangle {
        anchors.fill: parent
        gradient: Gradient { GradientStop { position: 0; color: root.theme.bg||"#091627" }
            GradientStop { position: .55; color: root.theme.panel||"#122a38" }
            GradientStop { position: 1; color: root.theme.end||"#151a31" } }
    }
    Canvas {
        id: backdrop; anchors.fill: parent
        onWidthChanged: requestPaint(); onHeightChanged: requestPaint()
        onPaint: {
            let c=getContext("2d"), w=width, h=height; c.clearRect(0,0,w,h)
            function glow(x,y,r,inner) {
                let g=c.createRadialGradient(x,y,0,x,y,r);g.addColorStop(0,inner);g.addColorStop(1,"rgba(0,0,0,0)")
                c.fillStyle=g;c.fillRect(0,0,w,h)
            }
            glow(w*.82,h*.12,w*.52,"rgba(48,173,159,.42)");glow(w*.23,h*.96,w*.52,"rgba(92,76,175,.52)")
            for(let i=0;i<22;i++){
                c.beginPath(); c.moveTo(-35,h*(.76+i*.009))
                c.bezierCurveTo(w*.2,h*(.16+i*.014),w*.65,h*(1.22-i*.012),w*1.12,h*(.18+i*.009))
                c.strokeStyle="rgba(110,210,202,"+(.027+.025*Math.sin(i/21*Math.PI))+")";c.lineWidth=2;c.stroke()
            }
        }
    }


    Row { x: root.pad; y:17; spacing:8
        Txt {text:"◉";color:root.theme.accent||"#9ce8cc";font.pixelSize:22}
        Txt {text:"Observer";font.pixelSize:22;font.weight:Font.DemiBold}
    }
    Txt {anchors.right:parent.right;anchors.rightMargin:root.pad;y:23;visible:!root.exporting;text:core.online?"Ядро 2.7.3":"Подключение…";color:core.online?"#afdecf":"#efbf84"}
    ColumnLayout {
        anchors.fill:parent;anchors.margins:root.pad;anchors.topMargin:island.height+32;anchors.bottomMargin:81;spacing:10
        RowLayout {Layout.fillWidth:true
            Txt {text:root.pages[root.page];font.pixelSize:root.width<850?24:34;font.weight:Font.DemiBold;Layout.fillWidth:true;maximumLineCount:1;elide:Text.ElideRight}
            Action {text:"В островок";onClicked:{compact.openIsland();root.hide()}}
            Action {text:"Обновить данные";enabled:core.online&&!root.busy;onClicked:core.command("reports.refresh",{})}
        }
        Txt {visible:!!(core.error||root.dataState.readError);text:core.error||root.dataState.readError||"";color:"#ffd0ab";Layout.fillWidth:true}
        Action {visible:!core.online; text:"Повторить подключение";onClicked:core.reconnect()}
        RowLayout {
            visible:root.page!==1 && (root.busy || !!root.op.error)
            Layout.fillWidth:true
            Txt {Layout.fillWidth:true;maximumLineCount:2;elide:Text.ElideRight;text:root.operationName+" · "+(root.op.error||root.op.stage||"Выполняется");color:root.op.error?"#ffc69d":"#a8ebcc"}
            Action {text:"Остановить";visible:root.busy;enabled:core.online;onClicked:core.command("operation.cancel",{operationId:root.op.id})}
        }
        GlassPane {
            Layout.fillWidth:true;Layout.fillHeight:true
            tint:root.theme.panel ? Qt.alpha(root.theme.panel,0.82) : "#c01c3345"
            StackLayout {
                anchors.fill:parent;anchors.margins:root.width<850?14:24;currentIndex:root.page
                ColumnLayout {
                    RowLayout {Layout.fillWidth:true
                        Txt {text:"Последний сбор NAT";font.pixelSize:19;font.weight:Font.DemiBold;Layout.fillWidth:true}
                        Action {text:root.showMetrics?"Свернуть сводку":"Показать сводку";onClicked:root.showMetrics=!root.showMetrics}
                        Action {text:"Сбор данных";onClicked:root.navigate(4)}
                    }
                    MetricStrip {
                        Layout.fillWidth:true
                        visible:root.showMetrics && (root.rows.length>0 || !!root.dataState.analysis) && implicitHeight>0 && parent.height>205
                        accent:root.theme.accent||"#9fe7d2"
                        items:[
                            {label:"Роутеры",value:root.rows.length,visible:root.showPanel("Routers")},
                            {label:"Отобрано NAT",value:root.dataState.selectedCount,visible:root.showPanel("Connections")},
                            {label:"TCP открыты",value:(root.dataState.analysis||{}).openTcp,visible:root.showPanel("Tcp")},
                            {label:"Проблемы",value:root.rows.filter(r=>r.status!=="COMPLETE").length,
                                warning:root.rows.some(r=>r.status!=="COMPLETE"),visible:root.showPanel("Issues")}
                        ]
                    }
                    Txt {visible:!root.rows.length;text:"Задайте адреса в разделе «Сбор данных» или откройте CSV в «Отчётах».";color:"#b9dbe2";Layout.fillWidth:true}
                    ListView {Layout.fillWidth:true;Layout.fillHeight:true;clip:true;model:root.rows
                        ScrollBar.vertical:ScrollBar {}
                        header:RowLayout {
                            width:ListView.view.width;height:32;visible:root.rows.length>0
                            Txt {text:"Роутер";Layout.fillWidth:true;color:"#b4cad8";font.pixelSize:12}
                            Txt {text:"Снимки";Layout.preferredWidth:80;color:"#b4cad8";font.pixelSize:12}
                            Txt {text:"Отобрано";Layout.preferredWidth:80;color:"#b4cad8";font.pixelSize:12}
                            Txt {text:"Статус · Всего";Layout.preferredWidth:165;color:"#b4cad8";font.pixelSize:12}
                        }
                        delegate:Item {required property var modelData;width:ListView.view.width;height:46
                            RowLayout {anchors.fill:parent;spacing:12
                                Rectangle {width:8;height:8;radius:4;color:modelData.status==="COMPLETE"?"#8ce4c4":"#efbb81"}
                                Txt {text:modelData.name;Layout.fillWidth:true;elide:Text.ElideRight;maximumLineCount:1}
                                Txt {text:modelData.samples||"—";Layout.preferredWidth:73}
                                Txt {text:modelData.selected||"—";Layout.preferredWidth:73}
                                Txt {text:modelData.status+"   ·   "+modelData.observations; Layout.preferredWidth:165;color:"#c3d7de";elide:Text.ElideRight;maximumLineCount:2}
                            }
                        }
                    }
                }
                ColumnLayout {
                    spacing:8
                    Txt {text:"Исходный CSV";font.pixelSize:19;font.weight:Font.DemiBold}
                    Txt {text:root.dataState.source||"Отчёт не выбран";Layout.fillWidth:true;elide:Text.ElideMiddle;maximumLineCount:2;color:"#bbd6e0"}
                    Flow {Layout.fillWidth:true;Layout.preferredHeight:childrenRect.height;spacing:6
                        Action {text:"Выбрать CSV";enabled:core.online&&!root.busy;onClicked:openCsv.open()}
                        Action {text:"Импорт потоков";enabled:core.online&&!root.busy;onClicked:importFlow.open()}
                        Action {text:"Сохранить CSV";enabled:core.online&&!root.busy&&!!root.dataState.source;onClicked:root.saveCopy("csv")}
                        Action {text:"Экспорт CSV и XLSX";enabled:core.online&&!root.busy&&!!root.dataState.source;onClicked:core.command("export.analysis",{})}
                    }
                    Txt {visible:!!root.op.command && root.op.command.indexOf("export.")===0;text:root.op.state==="running"?"Выполняется: "+root.op.stage:
                        ({"complete":"Выгрузка завершена","partial":"Частичный результат","error":"Ошибка выгрузки","cancelled":"Выгрузка отменена"})[root.op.state]||"";color:"#a8ebcc"}
                    Txt {visible:!!root.op.error;text:root.op.error||"";Layout.fillWidth:true;color:"#ffc69d"}
                    Txt {visible:!!root.result.path;text:"Сохранено CSV: "+(root.result.csvFiles||0)+" · "+root.pathPart(root.result.path);Layout.fillWidth:true}
                    Flow {Layout.fillWidth:true;Layout.preferredHeight:childrenRect.height;spacing:6
                        Action {visible:!!root.result.path;text:"Показать в папке";enabled:core.online;onClicked:core.command("result.reveal",{})}
                        Action {text:"Папка отчётов";enabled:core.online;onClicked:core.command("reports.folder",{})}
                        Action {text:"Открыть таблицу";enabled:!!root.dataState.source;onClicked:root.navigate(5)}
                        Action {visible:root.busy;text:"Отменить";onClicked:core.command("operation.cancel",{operationId:root.op.id})}
                    }
                    Item {Layout.fillHeight:true}
                }
                ColumnLayout {
                    Txt {text:"Сети назначения IPv4";font.pixelSize:19;font.weight:Font.DemiBold}
                    Txt {text:"Укажите CIDR через запятую. Пустое поле включает все назначения.";color:"#bad0dc";Layout.fillWidth:true}
                    Repeater {model:[{key:"nat",label:"Сбор NAT"},{key:"analysis",label:"Анализ CSV"}]
                        ColumnLayout {required property var modelData;Layout.fillWidth:true
                            Txt {text:modelData.label}
                            RowLayout {Layout.fillWidth:true
                                TextField {id:entry;Layout.fillWidth:true;selectByMouse:true
                                    property string saved:modelData.key==="nat"?(root.dataState.natFilter||""):(root.dataState.filter||"")
                                    onSavedChanged:if(!activeFocus)text=saved
                                    Component.onCompleted:text=saved
                                }
                                Action {text:"Сохранить";enabled:core.online&&!root.busy;onClicked:core.command("filters.save",{kind:modelData.key,text:entry.text})}
                            }
                        }
                    }
                    Item {Layout.fillHeight:true}
                }
                ColumnLayout {
                    RowLayout {
                        Layout.fillWidth:true
                        Txt {text:"Журнал сессии";font.pixelSize:19;font.weight:Font.DemiBold;Layout.fillWidth:true}
                        Action {text:"Копировать всё";enabled:!!(root.dataState.journal||[]).length;onClicked:core.copyJournal()}
                        Action {text:"Очистить";enabled:core.online;onClicked:core.command("journal.clear",{})}
                    }
                    Txt {visible:!(root.dataState.journal||[]).length;text:"Действий пока нет";color:"#aec8d5"}
                    ListView {Layout.fillWidth:true;Layout.fillHeight:true;clip:true;model:root.dataState.journal||[]
                        delegate:Txt {required property string modelData;width:ListView.view.width;text:modelData;topPadding:5;bottomPadding:5}
                    }
                }
                CollectionPage {id:collection}
                ReportTable {view:"csv";label:"Соединения"}
                AnalysisPage {}
                TrafficPage {main:root; onSelectFile:openTraffic.open();onSaveFile:root.saveCopy("traffic")}
                WidgetPage {desk:desktop}
                ColumnLayout {
                    Txt {text:"Неполный сбор и ошибки";font.pixelSize:19;font.weight:Font.DemiBold}
                    ListView {
                        Layout.fillWidth:true
                        Layout.fillHeight:true
                        clip:true
                        model:root.rows.filter(r=>r.status!=="COMPLETE")
                        delegate:Txt {required property var modelData;width:ListView.view.width;topPadding:7;text:modelData.name+"  ·  "+modelData.status}
                        Txt {visible:parent.count===0;text:"Нет проблемных роутеров в текущем отчёте";color:"#a6cdc9"}
                    }
                    Action {text:"Перейти к повторному сбору";enabled:!!root.dataState.retryCount;onClicked:root.navigate(4)}
                }
                SettingsPage {mode:"updates";main:root}
                SettingsPage {mode:"appearance";main:root}
                SettingsPage {mode:"guide";main:root}
            }
        }
    }
    GlassPane {
        width:Math.min(parent.width-24,565);height:52;radius:25
        anchors.horizontalCenter:parent.horizontalCenter;anchors.bottom:parent.bottom;anchors.bottomMargin:14;tint:"#f0192c3d"
        RowLayout {anchors.fill:parent;anchors.margins:6;spacing:3
            Repeater {model:root.pages.slice(0,4)
                Action {required property int index;required property string modelData;Layout.fillWidth:true;Layout.fillHeight:true
                    text:modelData;checkable:true;checked:root.page===index;onClicked:root.navigate(index)
                    background:Rectangle {radius:16;color:parent.checked?(root.theme.stroke||"#375c61"):"transparent";border.color:parent.visualFocus?"#a2f6d6":"transparent"}
                }
            }
            Action {id:more; text:"Ещё"; onClicked:other.open()
                Menu {id:other; y:-height
                    Instantiator {model:root.pages.slice(4)
                        delegate:MenuItem {required property int index; required property string modelData; text:modelData;onTriggered:root.navigate(index+4)}
                        onObjectAdded:(index,object)=>other.insertItem(index,object)
                        onObjectRemoved:(index,object)=>other.removeItem(object)
                    }
                }
            }
        }
    }
    GlassPane {
        id:island;z:3;anchors.horizontalCenter:parent.horizontalCenter;y:12;radius:18;tint:"#fb142837"
        width:root.expanded?Math.min(420,root.width-300):Math.min(257,root.width*.37)
        height:root.expanded?100:39
        Behavior on height {NumberAnimation{duration:130}}
        Behavior on width {NumberAnimation{duration:130}}
        Action {id:islandAction;anchors.horizontalCenter:parent.horizontalCenter;y:1;width:parent.width-2;height:36
            text:"◉   "+root.routerLabel+(root.expanded?"   −":"   +")
            Accessible.name:"Состояние сети"; Accessible.description:root.expanded?"Развёрнуто":"Свёрнуто"
            onClicked:root.expanded=!root.expanded
            background:Rectangle{radius:18;color:"transparent";border.color:islandAction.visualFocus?"#a2f6d6":"transparent"}
        }
        Txt {id:islandDetails;objectName:"IslandDetails";visible:root.expanded;x:14;y:44;width:parent.width-28;height:51
            text:root.details;elide:Text.ElideRight;maximumLineCount:2;color:"#d5eee5"
            Accessible.role:Accessible.StaticText;Accessible.name:text;Accessible.ignored:!visible
        }
    }
    Rectangle {anchors.left:island.right;anchors.leftMargin:5;y:16;visible:root.exporting;width:Math.min(badge.implicitWidth+20,(root.width-island.width)/2-12);height:32;radius:16;color:"#283b55"
        Txt {id:badge;anchors.centerIn:parent;width:parent.width-12;maximumLineCount:1;elide:Text.ElideMiddle;horizontalAlignment:Text.AlignHCenter
            text:(root.op.stage||"Экспорт")+(root.op.total?" "+root.op.done+"/"+root.op.total:"…");color:"#bfe2ff";font.pixelSize:12}
    }
    FileDialog {id:openTraffic;nameFilters:["CSV (*.csv)"];onAccepted:core.command("traffic.open",{path:core.filePath(selectedFile)})}
    FileDialog {id:importFlow;nameFilters:["CSV (*.csv)"];onAccepted:core.command("flow.import",{path:core.filePath(selectedFile)})}
    FileDialog {id:openCsv;nameFilters:["CSV (*.csv)"];onAccepted:core.command("reports.select",{path:core.filePath(selectedFile)})}
    FileDialog {id:saveCsv;fileMode:FileDialog.SaveFile;nameFilters:["CSV (*.csv)"];defaultSuffix:"csv"
        onAccepted:{core.command("export.csv",{path:core.filePath(selectedFile),view:root.exportView});root.navigate(1)}}
    Shortcut {sequence:"Esc";onActivated:root.expanded=false}
    Shortcut {sequence:"F1";onActivated:root.navigate(12)}
    onClosing:event=>{
        if (root.busy && core.online) {event.accepted=false;closePrompt.open()}
        else if (desktop.layout.editing && core.online) {event.accepted=false;layoutPrompt.open()}
        else Qt.quit()
    }
    Dialog {id:layoutPrompt;anchors.centerIn:parent;title:"Редактор раскладки";modal:true;standardButtons:Dialog.Ok
        Label {text:"Нажмите «Готово» для сохранения или «Отмена» для выхода из редактора."}
    }
    Dialog {id:closePrompt;anchors.centerIn:parent;title:"Выполняется операция";modal:true;standardButtons:Dialog.Ok
        Label {text:"Дождитесь завершения или воспользуйтесь кнопкой отмены."}
    }
}
