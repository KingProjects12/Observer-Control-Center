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
    property bool shuttingDown: false
    property bool showMetrics: true
    property int glassMode: 0
    property string exportView: "csv"
    readonly property var pages: [qsTr("Роутеры"),qsTr("Отчёты"),qsTr("Фильтры"),qsTr("Журнал"),qsTr("Сбор данных"),qsTr("Соединения"),qsTr("Анализ и TCP"),qsTr("TOP трафика"),
        qsTr("Виджеты рабочего стола"),qsTr("Проблемы"),qsTr("Обновления"),qsTr("Настройки"),qsTr("Справка")]
    readonly property var dataState: core.state || ({})
    readonly property var rows: dataState.routers || []
    readonly property var op: dataState.activity || ({})
    readonly property var result: dataState.receipt || ({})
    readonly property var theme: (dataState.themes||[]).find(t=>t.id===(dataState.settings||{}).theme) || ({})
    readonly property bool busy: op.state === "running"
    readonly property string operationName: ({"export.csv":qsTr("Копирование CSV"),"export.analysis":qsTr("Экспорт CSV и XLSX"),
        "analysis.run":qsTr("Анализ CSV"),"analysis.compare":qsTr("Сравнение периодов"),"analysis.tcp":qsTr("Проверка TCP"),
        "collection.nat":qsTr("Сбор NAT"),"collection.retry":qsTr("Повторный сбор"),"collection.traffic":qsTr("Сбор трафика"),
        "router.probe":qsTr("Проверка роутера"),"flow.import":qsTr("Импорт потоков"),"updates.check":qsTr("Проверка обновлений")})[op.command] || ""
    readonly property bool exporting: core.online && busy && (op.command === "export.csv" || op.command === "export.analysis")
    readonly property var islandSettings: (dataState.layout||{}).island||({})
    readonly property string exportText: (op.stage||qsTr("Экспорт"))+(op.total?" "+op.done+"/"+op.total:"…")
    readonly property string islandLabel: {
        if (busy && !exporting && islandSettings.Collection!==false)
            return (op.stage||operationName)+(op.total ? " "+op.done+"/"+op.total : "…")
        return islandSettings.Routers===false ? "Observer" : routerLabel
    }
    onExportingChanged: if(compact) compact.syncExport()
    readonly property int pad: width<850 ? 18 : 32
    readonly property string routerLabel: rows.length ? qsTr("Роутеров в отчёте: ")+rows.length : qsTr("Сбор ещё не запускался")
    readonly property string details: rows.length ? rows.map(r=>r.name+" · "+r.status).join("   /   ") : qsTr("В последнем отчёте нет статусов роутеров.")
    title: "Observer 2.8 — "+pages[page]+(expanded?qsTr(" · Состояние"):"")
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
        compact.temporary=false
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
    component Action: GlassButton {}

    Rectangle {
        anchors.fill: parent
        gradient: Gradient { GradientStop { position: 0; color: root.theme.bg||"#091627" }
            GradientStop { position: .55; color: root.theme.panel||"#122a38" }
            GradientStop { position: 1; color: root.theme.end||"#151a31" } }
    }
    Canvas {
        id: backdrop; anchors.fill: parent; opacity:root.glassMode===2 ? .14 : root.glassMode===1 ? 1 : .86
        onWidthChanged: requestPaint(); onHeightChanged: requestPaint()
        onPaint: {
            let c=getContext("2d"), w=width, h=height; c.clearRect(0,0,w,h)
            function glow(x,y,r,inner) {
                let g=c.createRadialGradient(x,y,0,x,y,r);g.addColorStop(0,inner);g.addColorStop(1,"rgba(0,0,0,0)")
                c.fillStyle=g;c.fillRect(0,0,w,h)
            }
            glow(w*.82,h*.12,w*.52,Qt.alpha(root.theme.accent||"#30ad9f",.27))
            glow(w*.23,h*.96,w*.52,Qt.alpha(root.theme.secondary||"#5c4caf",.33))
            for(let i=0;i<22;i++){
                c.beginPath(); c.moveTo(-35,h*(.76+i*.009))
                c.bezierCurveTo(w*.2,h*(.16+i*.014),w*.65,h*(1.22-i*.012),w*1.12,h*(.18+i*.009))
                c.strokeStyle="rgba(110,210,202,"+(.027+.025*Math.sin(i/21*Math.PI))+")";c.lineWidth=2;c.stroke()
            }
        }
    }


    onThemeChanged:if(backdrop)backdrop.requestPaint()
    Item {
        anchors.fill:parent
        visible:!!root.theme.snow && (root.dataState.settings||{}).snow!==false && root.visibility!==Window.Minimized && root.visible
        clip:true
        Repeater {
            model:parent.visible?32:0
            Rectangle {
                required property int index
                width:2+(index%3)
                height:width;radius:width/2
                color:"#80e5faff"
                property real phase:0
                x:((index*41+4)%103)/103*parent.width+8*Math.sin(phase*6+index)
                y:((phase+index*.37)%1)*(parent.height+10)-5
                NumberAnimation on phase {from:0;to:1;duration:11000+(index%7)*1500;loops:Animation.Infinite}
            }
        }
    }
    Row { x: root.pad; y:17; spacing:8
        Txt {text:"◉";color:root.theme.accent||"#9ce8cc";font.pixelSize:22}
        Txt {text:"Observer";font.pixelSize:22;font.weight:Font.DemiBold}
    }
    Column {
        anchors.right:parent.right;anchors.rightMargin:root.pad;y:13;spacing:2;visible:!root.exporting
        Txt {anchors.right:parent.right;text:root.dataState.version||"2.8";font.pixelSize:13;font.weight:Font.DemiBold}
        Txt {anchors.right:parent.right;text:core.online?qsTr("Ядро 2.7.3"):qsTr("Подключение…");font.pixelSize:12;color:core.online?"#afdecf":"#efbf84"}
    }
    ColumnLayout {
        anchors.fill:parent;anchors.margins:root.pad;anchors.topMargin:island.height+32;anchors.bottomMargin:81;spacing:10
        RowLayout {Layout.fillWidth:true
            Txt {text:root.pages[root.page];font.pixelSize:root.width<850?24:34;font.weight:Font.DemiBold;Layout.fillWidth:true;maximumLineCount:1;elide:Text.ElideRight}
            Action {text:qsTr("В островок");onClicked:{compact.openIsland(false);root.hide()}}
            Action {text:qsTr("Обновить данные");enabled:core.online&&!root.busy;onClicked:core.command("reports.refresh",{})}
        }
        Txt {visible:!!(core.error||root.dataState.readError);text:core.error||root.dataState.readError||"";color:"#ffd0ab";Layout.fillWidth:true}
        Action {visible:!core.online; text:qsTr("Повторить подключение");onClicked:core.reconnect()}
        RowLayout {
            visible:root.page!==1 && (root.busy || !!root.op.error)
            Layout.fillWidth:true
            Txt {Layout.fillWidth:true;maximumLineCount:2;elide:Text.ElideRight;text:root.operationName+" · "+(root.op.error||root.op.stage||qsTr("Выполняется"));color:root.op.error?"#ffc69d":"#a8ebcc"}
            Action {text:qsTr("Остановить");visible:root.busy;enabled:core.online;onClicked:core.command("operation.cancel",{operationId:root.op.id})}
        }
        GlassPane {
            Layout.fillWidth:true;Layout.fillHeight:true
            tint:Qt.alpha(root.theme.panel||"#1c3345",root.glassMode===2 ? 1 : root.glassMode===1 ? .67 : .82)
            StackLayout {
                anchors.fill:parent;anchors.margins:root.width<850?14:24;currentIndex:root.page
                ColumnLayout {
                    RowLayout {Layout.fillWidth:true
                        Txt {text:qsTr("Последний сбор NAT");font.pixelSize:19;font.weight:Font.DemiBold;Layout.fillWidth:true}
                        Action {text:root.showMetrics?qsTr("Свернуть сводку"):qsTr("Показать сводку");onClicked:root.showMetrics=!root.showMetrics}
                        Action {text:qsTr("Сбор данных");onClicked:root.navigate(4)}
                    }
                    MetricStrip {
                        Layout.fillWidth:true
                        visible:root.showMetrics && (root.rows.length>0 || !!root.dataState.analysis) && implicitHeight>0 && parent.height>205
                        accent:root.theme.accent||"#9fe7d2"
                        items:[
                            {label:qsTr("Роутеры"),value:root.rows.length,visible:root.showPanel("Routers")},
                            {label:qsTr("Отобрано NAT"),value:root.dataState.selectedCount,visible:root.showPanel("Connections")},
                            {label:qsTr("TCP открыты"),value:(root.dataState.analysis||{}).openTcp,visible:root.showPanel("Tcp")},
                            {label:qsTr("Проблемы"),value:root.rows.filter(r=>r.status!=="COMPLETE").length,
                                warning:root.rows.some(r=>r.status!=="COMPLETE"),visible:root.showPanel("Issues")}
                        ]
                    }
                    Txt {visible:!root.rows.length;text:qsTr("Задайте адреса в разделе «Сбор данных» или откройте CSV в «Отчётах».");color:"#b9dbe2";Layout.fillWidth:true}
                    ListView {Layout.fillWidth:true;Layout.fillHeight:true;clip:true;model:root.rows
                        ScrollBar.vertical:ScrollBar {}
                        header:RowLayout {
                            width:ListView.view.width;height:32;visible:root.rows.length>0
                            Txt {text:qsTr("Роутер");Layout.fillWidth:true;color:"#b4cad8";font.pixelSize:12}
                            Txt {text:qsTr("Снимки");Layout.preferredWidth:80;color:"#b4cad8";font.pixelSize:12}
                            Txt {text:qsTr("Отобрано");Layout.preferredWidth:80;color:"#b4cad8";font.pixelSize:12}
                            Txt {text:qsTr("Статус · Всего");Layout.preferredWidth:165;color:"#b4cad8";font.pixelSize:12}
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
                    Txt {text:qsTr("Исходный CSV");font.pixelSize:19;font.weight:Font.DemiBold}
                    Txt {text:root.dataState.source||qsTr("Отчёт не выбран");Layout.fillWidth:true;elide:Text.ElideMiddle;maximumLineCount:2;color:"#bbd6e0"}
                    Flow {Layout.fillWidth:true;Layout.preferredHeight:childrenRect.height;spacing:6
                        Action {text:qsTr("Выбрать CSV");enabled:core.online&&!root.busy;onClicked:openCsv.open()}
                        Action {text:qsTr("Импорт потоков");enabled:core.online&&!root.busy;onClicked:importFlow.open()}
                        Action {text:qsTr("Сохранить CSV");enabled:core.online&&!root.busy&&!!root.dataState.source;onClicked:root.saveCopy("csv")}
                        Action {text:qsTr("Экспорт CSV и XLSX");enabled:core.online&&!root.busy&&!!root.dataState.source;onClicked:core.command("export.analysis",{})}
                    }
                    RowLayout {
                        Layout.fillWidth:true
                        visible:(root.dataState.reportViews||[]).length>0
                        GlassChoice {
                            id:reportChoice
                            Accessible.name:qsTr("Таблицы текущего отчёта")
                            Layout.fillWidth:true
                            model:root.dataState.reportViews||[]
                            textRole:"name"
                            property string lastPath:""
                            currentIndex:Math.max(0,model.findIndex(v=>v.path===(lastPath||root.dataState.source)))
                            onActivated:i=>lastPath=model[i].path
                        }
                        Action {
                            text:qsTr("Показать в Observer")
                            enabled:core.online&&!root.busy && reportChoice.currentIndex>=0
                            onClicked:{
                                const view=reportChoice.model[reportChoice.currentIndex]
                                if(!view) return
                                core.command(view.traffic?"traffic.open":"reports.select",{path:view.path})
                                root.navigate(view.traffic?7:5)
                            }
                        }
                    }
                    Txt {visible:!!root.op.command && root.op.command.indexOf("export.")===0;text:root.op.state==="running"?qsTr("Выполняется: ")+root.op.stage:
                        ({"complete":qsTr("Выгрузка завершена"),"partial":qsTr("Частичный результат"),"error":qsTr("Ошибка выгрузки"),"cancelled":qsTr("Выгрузка отменена")})[root.op.state]||"";color:"#a8ebcc"}
                    Txt {visible:!!root.op.error;text:root.op.error||"";Layout.fillWidth:true;color:"#ffc69d"}
                    Txt {visible:!!root.result.path;text:qsTr("Сохранено CSV: ")+(root.result.csvFiles||0)+" · "+root.pathPart(root.result.path);Layout.fillWidth:true}
                    Flow {Layout.fillWidth:true;Layout.preferredHeight:childrenRect.height;spacing:6
                        Action {visible:!!root.result.path;text:qsTr("Показать в папке");enabled:core.online;onClicked:core.command("result.reveal",{})}
                        Action {text:qsTr("Папка отчётов");enabled:core.online;onClicked:core.command("reports.folder",{})}
                        Action {text:qsTr("Открыть таблицу");enabled:!!root.dataState.source;onClicked:root.navigate(5)}
                        Action {visible:root.busy;text:qsTr("Отменить");onClicked:core.command("operation.cancel",{operationId:root.op.id})}
                    }
                    Item {Layout.fillHeight:true}
                }
                ColumnLayout {
                    Txt {text:qsTr("Сети назначения IPv4");font.pixelSize:19;font.weight:Font.DemiBold}
                    Txt {text:qsTr("Укажите CIDR через запятую. Пустое поле включает все назначения.");color:"#bad0dc";Layout.fillWidth:true}
                    Repeater {model:["nat","analysis"]
                        ColumnLayout {
                            id:filterRow
                            required property string modelData
                            readonly property string label:modelData==="nat"?qsTr("Сбор NAT"):qsTr("Анализ CSV")
                            readonly property string saved:modelData==="nat"?(root.dataState.natFilter||""):(root.dataState.filter||"")
                            property string previous:""
                            property bool confirmed:false
                            property bool pending:false
                            readonly property bool draft:entry.text!==previous
                            Layout.fillWidth:true
                            function loadValue(value) { previous=value; entry.text=value; confirmed=false }
                            onSavedChanged:if(entry && !draft && !pending && previous!==saved)loadValue(saved)
                            Component.onCompleted:loadValue(saved)
                            Connections {
                                target:core
                                function onFilterSaved(kind,value) {
                                    if(kind!==filterRow.modelData) return
                                    filterRow.loadValue(value)
                                    filterRow.confirmed=true
                                    filterRow.pending=false
                                }
                                function onChanged() {
                                    if(!core.online || core.error) filterRow.pending=false
                                }
                            }
                            Txt {text:filterRow.label}
                            RowLayout {Layout.fillWidth:true
                                GlassField {id:entry;Layout.fillWidth:true;selectByMouse:true
                                    Accessible.name:qsTr("Фильтр · ")+filterRow.label
                                    readOnly:filterRow.pending
                                    onTextChanged:filterRow.confirmed=false
                                    onAccepted:if(storeFilter.enabled)storeFilter.clicked()
                                }
                                Action {
                                    id:storeFilter
                                    text:qsTr("Сохранить")
                                    Accessible.name:text+" · "+filterRow.label
                                    enabled:core.online&&!root.busy&&!filterRow.pending && filterRow.saved===filterRow.previous
                                    onClicked:{
                                        filterRow.confirmed=false
                                        filterRow.pending=true
                                        core.command("filters.save",{kind:filterRow.modelData,text:entry.text,previous:filterRow.previous})
                                    }
                                }
                                Action {
                                    visible:filterRow.previous!==filterRow.saved || filterRow.draft
                                    enabled:!filterRow.pending
                                    text:qsTr("Вернуть сохранённый")
                                    onClicked:filterRow.loadValue(filterRow.saved)
                                }
                            }
                            Txt {visible:filterRow.previous!==filterRow.saved && !filterRow.confirmed;Layout.fillWidth:true
                                text:qsTr("Фильтр изменён в другом окне. Верните сохранённый вариант перед повторным редактированием.");color:"#ffd0ab"}
                            Txt {visible:filterRow.confirmed;Layout.fillWidth:true;color:"#a8ebcc"
                                text:entry.text?qsTr("Фильтры сохранены."):qsTr("Сохранено. Все назначения.")}
                        }
                    }
                    Item {Layout.fillHeight:true}
                }
                ColumnLayout {
                    RowLayout {
                        Layout.fillWidth:true
                        Txt {text:qsTr("Журнал сессии");font.pixelSize:19;font.weight:Font.DemiBold;Layout.fillWidth:true}
                        Action {text:qsTr("Копировать всё");enabled:!!(root.dataState.journal||[]).length;onClicked:core.copyJournal()}
                        Action {text:qsTr("Очистить");enabled:core.online;onClicked:core.command("journal.clear",{})}
                    }
                    Txt {visible:!(root.dataState.journal||[]).length;text:qsTr("Действий пока нет");color:"#aec8d5"}
                    ListView {Layout.fillWidth:true;Layout.fillHeight:true;clip:true;model:root.dataState.journal||[]
                        delegate:Txt {required property string modelData;width:ListView.view.width;text:modelData;topPadding:5;bottomPadding:5}
                    }
                }
                CollectionPage {id:collection;onEditFilters:root.navigate(2)}
                ReportTable {view:"csv";label:qsTr("Соединения")}
                AnalysisPage {onEditFilters:root.navigate(2);onExportAnalysis:{root.navigate(1);core.command("export.analysis",{})}}
                TrafficPage {main:root; onSelectFile:openTraffic.open();onSaveFile:root.saveCopy("traffic")}
                WidgetPage {desk:desktop}
                ColumnLayout {
                    Txt {text:qsTr("Неполный сбор и ошибки");font.pixelSize:19;font.weight:Font.DemiBold}
                    ListView {
                        Layout.fillWidth:true
                        Layout.fillHeight:true
                        clip:true
                        model:root.rows.filter(r=>r.status!=="COMPLETE")
                        delegate:Txt {required property var modelData;width:ListView.view.width;topPadding:7;text:modelData.name+"  ·  "+modelData.status}
                        Txt {visible:parent.count===0;text:qsTr("Нет проблемных роутеров в текущем отчёте");color:"#a6cdc9"}
                    }
                    Action {text:qsTr("Перейти к повторному сбору");enabled:!!root.dataState.retryCount;onClicked:root.navigate(4)}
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
                DockButton {required property int index;required property string modelData;Layout.fillWidth:true;Layout.fillHeight:true;Layout.preferredWidth:115
                    text:modelData;glyph:index;chosen:root.page===index;accent:root.theme.accent||"#9bf9dd";onClicked:root.navigate(index)
                }
            }
            Action {id:more; text:qsTr("Ещё"); onClicked:other.open()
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
            text:"◉   "+root.islandLabel+(root.expanded?"   −":"   +")
            contentItem:Text {text:islandAction.text;elide:Text.ElideRight;verticalAlignment:Text.AlignVCenter;horizontalAlignment:Text.AlignHCenter;color:"#e6fbff";font:islandAction.font}
            Accessible.name:qsTr("Состояние сети"); Accessible.description:root.expanded?qsTr("Развёрнуто"):qsTr("Свёрнуто")
            onClicked:root.expanded=!root.expanded
            background:Rectangle{radius:18;color:"transparent";border.color:islandAction.visualFocus?"#a2f6d6":"transparent"}
        }
        Txt {id:islandDetails;objectName:"IslandDetails";visible:root.expanded;x:14;y:44;width:parent.width-28;height:51
            text:root.islandSettings.Routers===false ? "Observer "+(root.dataState.version||"2.8") : root.details;elide:Text.ElideRight;maximumLineCount:2;color:"#d5eee5"
            Accessible.role:Accessible.StaticText;Accessible.name:text;Accessible.ignored:!visible
        }
    }
    Rectangle {anchors.left:island.right;anchors.leftMargin:5;y:16;visible:root.exporting;width:Math.min(badge.implicitWidth+20,(root.width-island.width)/2-12);height:32;radius:16;color:"#283b55"
        Txt {id:badge;anchors.centerIn:parent;width:parent.width-12;maximumLineCount:1;elide:Text.ElideMiddle;horizontalAlignment:Text.AlignHCenter
            text:root.exportText;color:"#bfe2ff";font.pixelSize:12}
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
        else {
            // Only the main window owns shutdown. A tool window must never restore it on exit.
            shuttingDown=true
            compact.temporary=false
            compact.hide()
            event.accepted=true
            Qt.exit(0)
        }
    }
    Dialog {id:layoutPrompt;anchors.centerIn:parent;title:qsTr("Редактор раскладки");modal:true;standardButtons:Dialog.Ok
        implicitWidth:Math.min(root.width-40,475)
        Label {text:qsTr("Нажмите «Готово» для сохранения или «Отмена» для выхода из редактора.");wrapMode:Text.Wrap}
    }
    Dialog {id:closePrompt;anchors.centerIn:parent;title:qsTr("Выполняется операция");modal:true;standardButtons:Dialog.Ok
        implicitWidth:Math.min(root.width-40,445)
        Label {text:qsTr("Дождитесь завершения или воспользуйтесь кнопкой отмены.");wrapMode:Text.Wrap}
    }
}
