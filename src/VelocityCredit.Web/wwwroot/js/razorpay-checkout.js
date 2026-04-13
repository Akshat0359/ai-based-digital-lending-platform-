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
    }
};
