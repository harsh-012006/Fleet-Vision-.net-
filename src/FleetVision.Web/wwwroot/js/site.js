/**
 * FleetVision Enterprise Frontend Script
 */

// Theme Management
(function () {
  const THEME_KEY = 'fleetvision_theme';
  const savedTheme = localStorage.getItem(THEME_KEY) || 'dark';
  document.documentElement.setAttribute('data-theme', savedTheme);
  document.documentElement.setAttribute('data-bs-theme', savedTheme);

  window.toggleTheme = function () {
    const current = document.documentElement.getAttribute('data-theme') || 'dark';
    const next = current === 'dark' ? 'light' : 'dark';
    document.documentElement.setAttribute('data-theme', next);
    document.documentElement.setAttribute('data-bs-theme', next);
    localStorage.setItem(THEME_KEY, next);
    updateThemeIcon(next);
    window.dispatchEvent(new CustomEvent('themeChanged', { detail: { theme: next } }));
  };

  function updateThemeIcon(theme) {
    const icon = document.getElementById('themeToggleIcon');
    if (icon) {
      icon.className = theme === 'dark' ? 'bi bi-sun-fill text-warning' : 'bi bi-moon-stars-fill text-primary';
    }
  }

  document.addEventListener('DOMContentLoaded', () => {
    updateThemeIcon(savedTheme);
  });
})();

// Sidebar Toggle Management
document.addEventListener('DOMContentLoaded', () => {
  const toggleBtn = document.getElementById('sidebarToggleBtn');
  const sidebar = document.getElementById('appSidebar');

  if (toggleBtn && sidebar) {
    toggleBtn.addEventListener('click', () => {
      sidebar.classList.toggle('show');
    });
  }

  // Auto-dismiss alerts
  setTimeout(() => {
    const alerts = document.querySelectorAll('.alert-dismissible');
    alerts.forEach(alert => {
      const bsAlert = bootstrap.Alert.getInstance(alert) || new bootstrap.Alert(alert);
      bsAlert.close();
    });
  }, 6000);
});

// Live notification center and a single dismissible toast for incoming SignalR events.
(() => {
  let notificationCount = 0;
  let toastEventCount = 0;
  let suppressToastUntil = 0;
  let liveToast;

  const iconForType = (type) => {
    if (type === 'error') return 'bi bi-exclamation-octagon-fill text-danger';
    if (type === 'warning') return 'bi bi-exclamation-triangle-fill text-warning';
    return 'bi bi-info-circle-fill text-info';
  };

  function addToNotificationList(title, message, type) {
    const list = document.getElementById('topbarNotifList');
    const countBadge = document.getElementById('unreadNotifCount');
    if (!list || !countBadge) return;

    document.getElementById('emptyNotifMessage')?.remove();

    const item = document.createElement('div');
    item.className = 'list-group-item list-group-item-action py-2';

    const row = document.createElement('div');
    row.className = 'd-flex align-items-center gap-2';
    const icon = document.createElement('i');
    icon.className = `${iconForType(type)} fs-5`;

    const content = document.createElement('div');
    const heading = document.createElement('div');
    heading.className = 'fw-semibold small';
    heading.textContent = title;
    const description = document.createElement('div');
    description.className = 'text-muted';
    description.style.fontSize = '0.75rem';
    description.textContent = message;

    content.append(heading, description);
    row.append(icon, content);
    item.append(row);
    list.prepend(item);

    while (list.children.length > 10) {
      list.lastElementChild.remove();
    }

    notificationCount += 1;
    countBadge.textContent = notificationCount > 99 ? '99+' : String(notificationCount);
    countBadge.setAttribute('aria-label', `${notificationCount} new notifications`);
    countBadge.classList.remove('d-none');
  }

  function updateToast(title, message) {
    const toastTitle = document.getElementById('liveNotificationTitle');
    const toastMessage = document.getElementById('liveNotificationMessage');
    if (toastTitle) {
      toastTitle.textContent = toastEventCount > 1
        ? `${toastEventCount} new live notifications`
        : title;
    }
    if (toastMessage) {
      toastMessage.textContent = toastEventCount > 1
        ? `${title}: ${message}`
        : message;
    }
  }

  window.showLiveNotification = function (title, message, type = 'info') {
    addToNotificationList(title, message, type);

    const toastElement = document.getElementById('liveNotificationToast');
    if (!toastElement || typeof bootstrap === 'undefined') {
      window.showToast?.(title, message, type);
      return;
    }

    const icon = document.getElementById('liveNotificationIcon');
    if (icon) icon.className = `${iconForType(type)} me-2`;

    const toast = liveToast || (liveToast = bootstrap.Toast.getOrCreateInstance(toastElement, {
      autohide: false
    }));

    if (toastElement.classList.contains('show')) {
      toastEventCount += 1;
      updateToast(title, message);
      return;
    }

    if (Date.now() < suppressToastUntil) return;

    toastEventCount = 1;
    updateToast(title, message);
    toast.show();
  };

  document.addEventListener('DOMContentLoaded', () => {
    const toastElement = document.getElementById('liveNotificationToast');
    const hideButton = document.getElementById('hideLiveNotificationBtn');
    if (toastElement && hideButton) {
      hideButton.addEventListener('click', () => {
        suppressToastUntil = Date.now() + 30000;
      });
    }

    const notificationDropdown = document.getElementById('notifDropdown');
    if (notificationDropdown) {
      notificationDropdown.addEventListener('show.bs.dropdown', () => {
        notificationCount = 0;
        const countBadge = document.getElementById('unreadNotifCount');
        if (countBadge) {
          countBadge.textContent = '0';
          countBadge.setAttribute('aria-label', '0 new notifications');
          countBadge.classList.add('d-none');
        }
      });
    }
  });
})();

// Toast Notification Helper
window.showToast = function (title, message, type = 'info') {
  if (typeof Swal !== 'undefined') {
    const Toast = Swal.mixin({
      toast: true,
      position: 'top-end',
      showConfirmButton: false,
      timer: 3500,
      timerProgressBar: true,
      didOpen: (toast) => {
        toast.onmouseenter = Swal.stopTimer;
        toast.onmouseleave = Swal.resumeTimer;
      }
    });

    Toast.fire({
      icon: type,
      title: title,
      text: message
    });
  } else {
    console.log(`[${type.toUpperCase()}] ${title}: ${message}`);
  }
};
