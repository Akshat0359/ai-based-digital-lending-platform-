// VelocityCredit client-side download helper.
// Exposed to Blazor via IJSRuntime as `velocityCreditDownloads.saveAs`.
(function () {
    if (window.velocityCreditDownloads) {
        return;
    }

    function base64ToBytes(base64) {
        const binary = atob(base64);
        const len = binary.length;
        const bytes = new Uint8Array(len);
        for (let i = 0; i < len; i++) {
            bytes[i] = binary.charCodeAt(i);
        }
        return bytes;
    }

    window.velocityCreditDownloads = {
        /**
         * Triggers a browser download for the supplied base64-encoded bytes.
         * @param {string} fileName  The suggested filename (with extension).
         * @param {string} contentType  MIME type (e.g. "application/pdf").
         * @param {string} base64  Base64-encoded file bytes.
         */
        saveAs: function (fileName, contentType, base64) {
            const bytes = base64ToBytes(base64);
            const blob = new Blob([bytes], { type: contentType || 'application/octet-stream' });
            const url = URL.createObjectURL(blob);

            const anchor = document.createElement('a');
            anchor.href = url;
            anchor.download = fileName || 'download';
            anchor.rel = 'noopener';
            anchor.style.display = 'none';

            document.body.appendChild(anchor);
            anchor.click();
            document.body.removeChild(anchor);

            // Release the object URL after a short delay to let the browser
            // start the download before revoking it.
            setTimeout(function () { URL.revokeObjectURL(url); }, 1000);
        }
    };
})();
