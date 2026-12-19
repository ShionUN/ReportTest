function updateOutputFileNames() {
    var grid = document.getElementById('gvReports');
    if (!grid) return;

    var rows = grid.rows;

    for (var i = 1; i < rows.length; i++) {
        var row = rows[i];
        var filenameElement = row.querySelector('.output-filename');
        if (!filenameElement) continue;

        var filename = filenameElement.getAttribute('data-filename') || '';
        var prefix = '';

        if (row.getAttribute('data-multiple') !== '1') {
            // 単一条件：基準日の選択値を表示
            var ddl = row.querySelector('.condition-item select');

            if (ddl) {
                prefix = ddl.value;
            }
        } else {
            // 複数条件：項目名を角括弧で表示
            var labels = row.querySelectorAll('.condition-label');

            for (var j = 0; j < labels.length; j++) {
                prefix += '[' + labels[j].textContent.trim().replace(/\s*\*$/, '') + ']';
            }
        }

        filenameElement.textContent = prefix + filename;
    }
}

function updateSelectionSummary() {
    var grid = document.getElementById('gvReports');
    if (!grid) return;
    var summary = document.getElementById('selectionSummary');
    var rows = grid.rows;
    var selected = [];

    for (var i = 1; i < rows.length; i++) {
        var row = rows[i];
        var checkbox = row.querySelector('input[type="checkbox"]');

        if (checkbox && checkbox.checked) {
            row.classList.add('selected-row');
            selected.push(row);
        } else {
            row.classList.remove('selected-row');
        }
    }

    // ダウンロードボタン：選択がない場合は無効化
    document.getElementById('btnDownload').disabled = selected.length === 0;

    if (selected.length === 0) {
        summary.textContent = 'ダウンロードする帳票を選択してください。';
    } else if (selected.length === 1) {
        var title = selected[0].querySelector('.report-title').textContent.trim();
        var items = selected[0].querySelectorAll('.condition-item');
        var conditions = [];

        for (var j = 0; j < items.length; j++) {
            var label = items[j].querySelector('.condition-label');
            var control = items[j].querySelector('select, input[type="text"], input[type="tel"]');
            if (!label || !control) continue;

            var name = label.textContent.trim().replace(/\s*\*$/, '');
            var value = control.value;

            if (control.tagName === 'SELECT' && value !== '') {
                value = control.selectedIndex >= 0 ? control.options[control.selectedIndex].text : '';
            }

            conditions.push(name + '：' + value);
        }

        summary.textContent = '選択帳票：' + title + '（' + conditions.join('、') + '）';
    } else {
        summary.textContent = '選択帳票：' + selected.length + '件';
    }
}

var DOWNLOAD_POLL_INTERVAL = 1000;
var DOWNLOAD_TIMEOUT = 60000;
var downloading = false;

function setDownloadState(active, label) {
    downloading = active;

    var button = document.getElementById('btnDownload');

    if (active) {
        button.classList.add('downloading');
    } else {
        button.classList.remove('downloading');
    }

    button.value = label;

    var btnExecProc = document.getElementById('btnExecProc');
    if (btnExecProc) btnExecProc.disabled = active;
}

function preventDoubleDownload() {
    if (downloading) return false;

    var msg = document.getElementById('lblMessage');
    msg.textContent = '';
    msg.className = 'message';

    document.getElementById('hidScrollTop').value =
        document.getElementById('pnlReportList').scrollTop;

    setDownloadState(true, '帳票作成中...');

    return true;
}

function startDownloads(batchId, reportIds) {
    setDownloadState(true, 'ダウンロード中...');

    var index = 0;

    function downloadNext() {
        if (index >= reportIds.length) {
            finishDownload();
            return;
        }

        downloadReport(batchId, reportIds[index], function (message) {
            if (message) {
                finishDownload(message);
                return;
            }

            index++;
            downloadNext();
        });
    }

    downloadNext();
}

function downloadReport(batchId, reportId, callback) {
    var cookieName = 'download_' + batchId + '_' + reportId;

    deleteCookie(cookieName);

    var iframe = document.createElement('iframe');
    iframe.style.display = 'none';
    iframe.src = 'Download.ashx?batch=' + encodeURIComponent(batchId) + '&report=' + encodeURIComponent(reportId);

    document.body.appendChild(iframe);

    waitForDownload(cookieName, callback);
}

function waitForDownload(cookieName, callback) {
    var startTime = Date.now();

    function checkStatus() {
        var status = getCookie(cookieName);

        if (status === 'ready') {
            deleteCookie(cookieName);
            callback();
        } else if (status === 'error') {
            deleteCookie(cookieName);
            callback('ダウンロードに失敗しました。');
        } else if (Date.now() - startTime >= DOWNLOAD_TIMEOUT) {
            deleteCookie(cookieName);
            callback('ダウンロードの応答がタイムアウトしました。');
        } else {
            setTimeout(checkStatus, DOWNLOAD_POLL_INTERVAL);
        }
    }

    setTimeout(checkStatus, DOWNLOAD_POLL_INTERVAL);
}

function finishDownload(message) {
    setDownloadState(false, 'ダウンロード');
    updateSelectionSummary();

    if (message) {
        var msg = document.getElementById('lblMessage');
        msg.textContent = message;
        msg.className = 'message error';
    }
}

function getCookie(name) {
    var cookies = document.cookie.split(';');

    for (var i = 0; i < cookies.length; i++) {
        var cookie = cookies[i].trim();

        if (cookie.indexOf(name + '=') === 0) {
            return cookie.substring(name.length + 1);
        }
    }

    return '';
}

function deleteCookie(name) {
    document.cookie = name + '=; path=/; expires=Thu, 01 Jan 1970 00:00:00 GMT';
}

document.addEventListener('DOMContentLoaded', function () {
    var grid = document.getElementById('gvReports');
    if (!grid) return;

    grid.addEventListener('change', function (e) {
        updateSelectionSummary();

        if (e.target.tagName === 'SELECT') {
            updateOutputFileNames();
        }
    });

    grid.addEventListener('input', updateSelectionSummary);

    var cells = grid.querySelectorAll('td:first-child, td:nth-child(2)');

    for (var i = 0; i < cells.length; i++) {
        cells[i].addEventListener('click', function (e) {
            var checkbox = this.parentNode.querySelector('input[type="checkbox"]');

            if (!checkbox || checkbox.disabled || e.target === checkbox) {
                return;
            }

            checkbox.click();
        });
    }

    updateSelectionSummary();
    updateOutputFileNames();

    // スクロール位置の復元
    document.getElementById('pnlReportList').scrollTop =
        Number(document.getElementById('hidScrollTop').value);
});
