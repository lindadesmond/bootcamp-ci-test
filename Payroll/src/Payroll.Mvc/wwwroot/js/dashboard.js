// The dashboard (Week 12): another month without another page
import { getHtml, post } from './payroll-fetch.js';

const picker = document.querySelector('#month');
const panel = document.querySelector('#month-panel');
const problem = document.querySelector('#message-area');
document.querySelectorAll('[data-no-js]').forEach((e) => e.remove());

let latest; // the question we are waiting for

// All of the month's payslips are in the page already, so DataTables does
// the searching and paging by itself: no serverSide
function payslipTable() {
  new DataTable('#payslips', { pageLength: 10, order: [[5, 'desc']] });
}

async function showMonth(month) {
  latest?.abort(); // a slow answer about February must not replace March
  latest = new AbortController();
  const { signal } = latest;
  panel.setAttribute('aria-busy', 'true');
  problem.textContent = '';
  try {
    panel.innerHTML = await getHtml(`/dashboard/month/${month}`, { signal });
    payslipTable();
    // The address follows: refresh and bookmark show the same month
    history.replaceState(null, '', `/dashboard?month=${month}`);
  } catch (error) {
    if (!signal.aborted) {
      problem.textContent = `${month} could not be shown. ${error.message}`;
    }
  } finally {
    if (!signal.aborted) {
      panel.removeAttribute('aria-busy');
    }
  }
}

picker.addEventListener('change', () => showMonth(picker.value));

// Week 14: "forget what you remember", then the same month again. A NEW
// month is not in the list yet: the page itself has to come again for that.
document.querySelector('#refresh').addEventListener('submit', async (event) => {
  event.preventDefault();
  try {
    await post('/dashboard/refresh');
    location.reload();
  } catch (error) {
    problem.textContent = `Not refreshed. ${error.message}`;
  }
});

payslipTable();
