window.tntAnalytics = {
    formatLocalTimestamps: function () {
        document.querySelectorAll('time.local-datetime').forEach(el => {
            const dt = new Date(el.getAttribute('datetime'));
            if (!isNaN(dt)) {
                el.textContent = dt.toLocaleString();
            }
        });
    },

    setReadStatus: async function (id, isRead) {
        try {
            const tokenEl = document.querySelector('input[name="__RequestVerificationToken"]');
            const response = await fetch('/api/Analytics/SetReadStatus', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': tokenEl ? tokenEl.value : ''
                },
                body: JSON.stringify({ id: id, isRead: isRead })
            });

            if (!response.ok) {
                alert('Failed to update read status.');
                return false;
            }

            return true;
        } catch (error) {
            alert('Network error while updating read status.');
            return false;
        }
    }
};
