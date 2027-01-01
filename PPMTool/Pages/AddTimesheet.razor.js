// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

(() => {
    const getHoursInput = target =>
        target instanceof HTMLInputElement
            ? target.closest('.timesheet-hours-input')
            : null;

    const focusNextRow = input => {
        // Keeping the same column makes Enter match spreadsheet-style vertical entry
        const cell = input.closest('td');
        const nextRow = cell?.closest('tr')?.nextElementSibling;
        const nextInput = nextRow
            ?.children[cell.cellIndex]
            ?.querySelector('input.timesheet-hours-input, .timesheet-hours-input input');

        nextInput?.focus();
        nextInput?.select();
    };

    // Use event delegation so this also handles inputs recreated by Radzen rerenders
    const handleEnter = event => {
        if (event.key !== 'Enter') {
            return;
        }

        const hoursInput = getHoursInput(event.target);
        if (!hoursInput) {
            return;
        }

        event.preventDefault();
        event.stopPropagation();

        // Enter saves the value and moves to the next row without submitting the form
        event.target.blur();
        focusNextRow(event.target);
    };

    // Run before the input's normal Enter behaviour so preventDefault() can stop form submission
    document.addEventListener('keydown', handleEnter, true);
})();
