window.tntAnalytics = {
    formatLocalTimestamps: function (root = document) {
        root.querySelectorAll('time.local-datetime').forEach(el => {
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
    },

    initIndex: function (options) {
        const showAll = Boolean(options && options.showAll);
        let currentSelectedId = options && options.selectedId ? options.selectedId : null;

        const listTable = document.getElementById('analyticsListTable');
        const detailsPane = document.getElementById('analyticDetailsPane');
        const filterSelectedId = document.getElementById('filterSelectedId');

        const updateRowReadState = function (row, isRead, isSelected) {
            if (!row) return;
            const btn = row.querySelector('.toggle-read-btn');
            if (btn) {
                btn.dataset.isRead = isRead.toString();
                btn.textContent = isRead ? 'Mark Unread' : 'Mark Read';
            }
            row.classList.toggle('table-primary', isSelected);
            row.classList.toggle('table-secondary', !isSelected && isRead);
            row.classList.toggle('text-muted', !isSelected && isRead);
        };

        const updateDetailsReadState = function (id, isRead) {
            if (!detailsPane) return;
            const btn = detailsPane.querySelector('#toggleReadBtn');
            const badge = detailsPane.querySelector('#readStatusBadge');
            if (!btn || parseInt(btn.dataset.id, 10) !== id) return;

            btn.dataset.isRead = isRead.toString();
            btn.textContent = isRead ? 'Mark Unread' : 'Mark Read';

            if (badge) {
                badge.textContent = isRead ? 'Read' : 'Unread';
                badge.classList.toggle('bg-secondary', isRead);
                badge.classList.toggle('bg-primary', !isRead);
            }
        };

        const selectAnalytic = async function (id) {
            if (!detailsPane) return;

            try {
                const response = await fetch(`/Analytics/DetailsPartial/${id}`);
                if (!response.ok) {
                    alert('Failed to load analytic details.');
                    return;
                }

                const html = await response.text();
                detailsPane.innerHTML = html;
                window.tntAnalytics.formatLocalTimestamps(detailsPane);

                if (currentSelectedId !== null && currentSelectedId !== id && listTable) {
                    const prevRow = listTable.querySelector(`tr[data-analytic-id="${currentSelectedId}"]`);
                    if (prevRow) {
                        const prevBtn = prevRow.querySelector('.toggle-read-btn');
                        const prevRead = prevBtn ? prevBtn.dataset.isRead === 'true' : true;
                        updateRowReadState(prevRow, prevRead, false);
                    }
                }

                currentSelectedId = id;
                if (filterSelectedId) {
                    filterSelectedId.value = id.toString();
                }

                if (listTable) {
                    const row = listTable.querySelector(`tr[data-analytic-id="${id}"]`);
                    updateRowReadState(row, true, true);
                }

                const url = new URL(window.location.href);
                url.searchParams.set('selectedId', id.toString());
                window.history.replaceState(null, '', url.toString());
            } catch (error) {
                alert('Network error while loading analytic details.');
            }
        };

        if (listTable) {
            listTable.addEventListener('click', async function (e) {
                const toggleBtn = e.target.closest('.toggle-read-btn');
                if (toggleBtn) {
                    e.stopPropagation();
                    const id = parseInt(toggleBtn.dataset.id, 10);
                    const currentlyRead = toggleBtn.dataset.isRead === 'true';
                    const nextRead = !currentlyRead;

                    if (!await window.tntAnalytics.setReadStatus(id, nextRead)) {
                        return;
                    }

                    const row = toggleBtn.closest('tr');
                    const isSelected = currentSelectedId === id;
                    if (!showAll && nextRead && !isSelected) {
                        row.remove();
                    } else {
                        updateRowReadState(row, nextRead, isSelected);
                    }

                    updateDetailsReadState(id, nextRead);
                    return;
                }

                const row = e.target.closest('.analytic-row');
                if (row) {
                    const id = parseInt(row.dataset.analyticId, 10);
                    if (!isNaN(id)) {
                        await selectAnalytic(id);
                    }
                }
            });
        }

        if (detailsPane) {
            detailsPane.addEventListener('click', async function (e) {
                const toggleBtn = e.target.closest('#toggleReadBtn');
                if (!toggleBtn) return;

                const id = parseInt(toggleBtn.dataset.id, 10);
                const currentlyRead = toggleBtn.dataset.isRead === 'true';
                const nextRead = !currentlyRead;

                if (!await window.tntAnalytics.setReadStatus(id, nextRead)) {
                    return;
                }

                updateDetailsReadState(id, nextRead);

                if (listTable) {
                    const row = listTable.querySelector(`tr[data-analytic-id="${id}"]`);
                    updateRowReadState(row, nextRead, currentSelectedId === id);
                }
            });
        }
    }
};
