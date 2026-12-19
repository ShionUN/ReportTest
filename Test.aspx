<%@ Page Title="" Language="vb" AutoEventWireup="false" MasterPageFile="~/Site.Master" CodeBehind="Test.aspx.vb" Inherits="WebT1.Test" %>

<asp:Content ID="Content1" ContentPlaceHolderID="MainContent" runat="server">
    <%-- 操作エリア --%>
    <asp:Panel ID="pnlActionBar" runat="server" CssClass="action-bar">
        <asp:Button ID="btnDownload" runat="server" Text="ダウンロード" CssClass="download-button"
            OnClientClick="return preventDoubleDownload();" OnClick="btnDownload_Click" ClientIDMode="Static" />

        <div id="selectionSummary" class="selection-summary" aria-live="polite">
            ダウンロードする帳票を選択してください。
        </div>

        <asp:Button ID="btnExecProc" runat="server" Text="ストアド実行" CssClass="stored-button" OnClick="btnExecProc_Click" ClientIDMode="Static" />
    </asp:Panel>

    <%-- メッセージ --%>
    <asp:Label ID="lblMessage" runat="server" CssClass="message" ClientIDMode="Static" />

    <%-- スクロール位置保存用 --%>
    <asp:HiddenField ID="hidScrollTop" runat="server" ClientIDMode="Static" />

    <%-- 帳票リスト --%>
    <asp:Panel ID="pnlReportList" runat="server" CssClass="report-list" ClientIDMode="Static">
        <asp:GridView ID="gvReports" runat="server" AutoGenerateColumns="False" CssClass="report-grid" GridLines="None"
            DataKeyNames="処理ID" OnRowDataBound="gvReports_RowDataBound" ClientIDMode="Static">
            <Columns>
                <asp:TemplateField HeaderText="">
                    <ItemTemplate>
                        <div class="report-select">
                            <span class="report-no"><%# Container.DataItemIndex + 1 %></span>
                            <asp:CheckBox ID="chkSelect" runat="server" />
                        </div>
                    </ItemTemplate>
                </asp:TemplateField>
                <asp:BoundField DataField="タイトル" HeaderText="タイトル">
                    <ItemStyle CssClass="report-title" />
                </asp:BoundField>
                <asp:TemplateField HeaderText="抽出条件">
                    <ItemTemplate>
                        <asp:PlaceHolder ID="phConditions" runat="server" />
                    </ItemTemplate>
                </asp:TemplateField>
                <asp:TemplateField HeaderText="作成データ">
                    <ItemTemplate>
                        <span class="output-filename" data-filename='<%#: Eval("ファイル").ToString() &
                                            If(Convert.ToByte(Eval("EXCEL種類")) = 0, ".csv", ".xlsm") %>'></span>
                    </ItemTemplate>
                </asp:TemplateField>
            </Columns>
        </asp:GridView>
    </asp:Panel>

    <%-- スクリプト --%>
    <script src="js/core.js"></script>
</asp:Content>
