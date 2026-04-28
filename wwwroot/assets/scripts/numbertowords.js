(function ($) {
    'use strict';

    // Allow: single leading '-', digits, one '.', up to 2 digits after '.'.
    // Used to sanitise raw text as the user types.
    function sanitise(raw) {
        if (!raw) return '';
        var negative = raw.charAt(0) === '-';
        var body = raw.replace(/[^0-9.]/g, '');
        var firstDot = body.indexOf('.');
        if (firstDot !== -1) {
            var head = body.slice(0, firstDot).replace(/\./g, '');
            var tail = body.slice(firstDot + 1).replace(/\./g, '').slice(0, 2);
            body = head + '.' + tail;
        }
        return (negative ? '-' : '') + body;
    }

    // Insert thousands commas into the integer portion. Cents kept untouched.
    function withCommas(sanitised) {
        if (!sanitised) return '';
        var negative = sanitised.charAt(0) === '-';
        var body = negative ? sanitised.slice(1) : sanitised;
        var dot = body.indexOf('.');
        var intPart = dot === -1 ? body : body.slice(0, dot);
        var rest    = dot === -1 ? ''   : body.slice(dot);
        // Only format when integer portion is non-empty.
        if (intPart.length > 0) {
            intPart = intPart.replace(/\B(?=(\d{3})+(?!\d))/g, ',');
        }
        return (negative ? '-' : '') + intPart + rest;
    }

    // Count digits to the left of the caret (ignoring commas/minus) so we can
    // restore the caret after reformatting.
    function digitsBeforeCaret(value, caret) {
        var n = 0;
        for (var i = 0; i < caret && i < value.length; i++) {
            var ch = value.charAt(i);
            if ((ch >= '0' && ch <= '9') || ch === '.') n++;
        }
        return n;
    }
    function caretForDigits(formatted, digitCount) {
        var n = 0;
        for (var i = 0; i < formatted.length; i++) {
            var ch = formatted.charAt(i);
            if ((ch >= '0' && ch <= '9') || ch === '.') n++;
            if (n === digitCount) return i + 1;
        }
        return formatted.length;
    }

    function attachInputHandler($input) {
        $input.on('input', function () {
            var el = this;
            var before = el.value;
            var caret = el.selectionStart;
            var digits = digitsBeforeCaret(before, caret);

            var cleaned = sanitise(before);
            var formatted = withCommas(cleaned);
            if (formatted !== before) {
                el.value = formatted;
                var newCaret = caretForDigits(formatted, digits);
                try { el.setSelectionRange(newCaret, newCaret); } catch (e) { /* ignore */ }
            }
        });
    }

    // Client-side validation — mirrors the server rules, for immediate UX feedback.
    function validate(value) {
        if (!value) return 'Please enter a number.';
        if (!/^-?[\d,]+(\.\d{1,2})?$/.test(value)) return 'Input must be numeric.';
        return null;
    }

    // Minimal HTML escape — everything untrusted goes through this before concatenation.
    function esc(s) { return $('<div>').text(s == null ? '' : String(s)).html(); }

    function renderError($slot, message) {
        $slot.html(message
            ? '<div class="alert alert-danger" role="alert">' + esc(message) + '</div>'
            : '');
    }

    function renderResult($slot, output) {
        $slot.html(
            '<div class="card"><div class="card-header">Result</div>' +
            '<div class="card-body"><p class="card-text fs-5 fw-semibold">' +
            esc(output) +
            '</p></div></div>'
        );
    }

    function renderTrace($slot, trace) {
        if (!trace) { $slot.empty(); return; }
        var rows = '';
        for (var i = 0; i < trace.chunks.length; i++) {
            var s = trace.chunks[i];
            rows +=
                '<tr>' +
                '<td>' + (i + 1) + '</td>' +
                '<td><code>' + esc(s.chunk) + '</code></td>' +
                '<td>' + esc(s.scaleIndex) + '</td>' +
                '<td>' + (s.scaleWord ? esc(s.scaleWord) : '—') + '</td>' +
                '<td>' + (s.chunkWords ? esc(s.chunkWords) : '(skipped)') + '</td>' +
                '</tr>';
        }
        var cents = trace.centsPart || '(none)';
        $slot.html(
            '<div class="card mt-4"><div class="card-header">Conversion trace</div><div class="card-body">' +
            '<dl class="row mb-3">' +
            '<dt class="col-sm-3">Cleansed input</dt><dd class="col-sm-9"><code>' + esc(trace.cleansed) + '</code></dd>' +
            '<dt class="col-sm-3">Integer part</dt><dd class="col-sm-9"><code>' + esc(trace.integerPart) + '</code></dd>' +
            '<dt class="col-sm-3">Cents part</dt><dd class="col-sm-9"><code>' + esc(cents) + '</code></dd>' +
            '</dl>' +
            '<table class="table table-sm table-striped">' +
            '<thead><tr><th>Pop order</th><th>Chunk</th><th>Scale idx</th><th>Scale word</th><th>Chunk words</th></tr></thead>' +
            '<tbody>' + rows + '</tbody></table>' +
            '</div></div>'
        );
    }

    function attachAsyncSubmit($form) {
        $form.on('submit', function (e) {
            e.preventDefault();

            var $input = $form.find('#Input');
            var $errorSlot = $('#ntw-error-slot');
            var $resultSlot = $('#ntw-result-slot');
            var $traceSlot = $('#ntw-trace-slot');

            var value = $input.val();
            var err = validate(value);
            if (err) { renderError($errorSlot, err); $resultSlot.empty(); $traceSlot.empty(); return; }

            var token = $form.find('input[name="__RequestVerificationToken"]').val();

            $.ajax({
                url: '/api/convert',
                method: 'POST',
                contentType: 'application/json',
                headers: { 'RequestVerificationToken': token },
                data: JSON.stringify({ Input: value, IncludeTrace: true })
            }).done(function (data) {
                renderError($errorSlot, null);
                renderResult($resultSlot, data.output);
                renderTrace($traceSlot, data.trace);
            }).fail(function (xhr) {
                var msg = (xhr.responseJSON && xhr.responseJSON.error) || 'Conversion failed.';
                renderError($errorSlot, msg);
                $resultSlot.empty();
                $traceSlot.empty();
            });
        });
    }

    $(function () {
        var $input = $('#Input');
        if ($input.length) attachInputHandler($input);

        $('form[data-async="true"]').each(function () {
            attachAsyncSubmit($(this));
        });
    });
})(jQuery);
