window.razorpayInterop = {
    openCheckout: function (options) {
        return new Promise(function (resolve) {
            if (typeof Razorpay === 'undefined') {
                resolve({ success: false, cancelled: false, error: 'Razorpay SDK not loaded. Please refresh and try again.' });
                return;
            }

            var rzp = new Razorpay({
                key: options.keyId,
                amount: options.amountInPaise,
                currency: options.currency || 'INR',
                name: 'Velocity Credit',
                description: options.description || 'EMI Payment',
                order_id: options.orderId,
                prefill: {
                    name: options.borrowerName || '',
                    email: options.borrowerEmail || '',
                    contact: options.borrowerPhone || ''
                },
                theme: {
                    color: '#6750A4'
                },
                handler: function (response) {
                    resolve({
                        success: true,
                        cancelled: false,
                        razorpayPaymentId: response.razorpay_payment_id,
                        razorpayOrderId: response.razorpay_order_id,
                        razorpaySignature: response.razorpay_signature
                    });
                },
                modal: {
                    ondismiss: function () {
                        resolve({ success: false, cancelled: true });
                    },
                    escape: true,
                    backdropclose: false
                }
            });

            rzp.on('payment.failed', function (response) {
                resolve({
                    success: false,
                    cancelled: false,
                    error: response.error ? response.error.description : 'Payment failed'
                });
            });

            rzp.open();
        });
    },

    printReceipt: function () {
        window.print();
    },

    /**
     * Open an external hosted URL (e.g. Razorpay's e-mandate authorization page)
     * in a new tab so the borrower's session in the credit app is preserved.
     * Falls back to a same-tab navigation if the popup is blocked.
     *
     * The URL is restricted to https on a small allow-list of Razorpay-owned
     * hosts before any navigation happens; any other input causes the helper
     * to no-op and return false. This is a defence-in-depth check against an
     * upstream component supplying an unsafe URL — backend validation in
     * `RazorpayService` is still the source of truth.
     * Phase 03 §22.6.
     */
    openHostedUrlInNewTab: function (url) {
        if (!url || !razorpayInterop._isAllowedHostedUrl(url)) {
            return false;
        }
        try {
            var win = window.open(url, '_blank', 'noopener,noreferrer');
            if (!win || win.closed || typeof win.closed === 'undefined') {
                window.location.href = url;
                return false;
            }
            return true;
        } catch (e) {
            window.location.href = url;
            return false;
        }
    },

    /**
     * Returns true only for `https://` URLs whose hostname is razorpay.com or
     * a subdomain of it (e.g. `rzp.io` is also accepted because Razorpay
     * issues short-URLs from that host). Internal — not exposed to .NET.
     */
    _isAllowedHostedUrl: function (url) {
        try {
            var u = new URL(url, window.location.href);
            if (u.protocol !== 'https:') {
                return false;
            }
            var host = u.hostname.toLowerCase();
            return host === 'razorpay.com'
                || host.endsWith('.razorpay.com')
                || host === 'rzp.io'
                || host.endsWith('.rzp.io');
        } catch (e) {
            return false;
        }
    },

    /**
     * Stash a return-to URL in localStorage so a screen rendered after the
     * borrower returns from a Razorpay hosted flow can pick up where the
     * earlier screen left off. Read with `readReturnTo` then cleared.
     * Phase 03 §22.6.
     */
    prefersReturnTo: function (url) {
        try {
            if (url) {
                window.localStorage.setItem('razorpay_return_to', url);
            } else {
                window.localStorage.removeItem('razorpay_return_to');
            }
        } catch (e) {
            // localStorage may be disabled (private browsing); ignore.
        }
    },

    /** Counterpart of <c>prefersReturnTo</c>; pops and clears the entry. */
    readReturnTo: function () {
        try {
            var v = window.localStorage.getItem('razorpay_return_to');
            if (v) {
                window.localStorage.removeItem('razorpay_return_to');
            }
            return v;
        } catch (e) {
            return null;
        }
    }
};
