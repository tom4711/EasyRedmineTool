# Buchungsdatum: Woche und Tagesliste

## Ziel

Wer Zeiten erst Wochen später nachträgt, sieht beim Buchen, was am gewählten Tag schon gebucht ist. So lässt sich eine Dopplung vermeiden, ohne denselben Tag in der Auswertung nachzuschlagen.

## Entscheidungen

Die Buchungsseite bekommt das zuerst. Die Auswertung bleibt der Quartalsüberblick und bekommt in diesem Schritt keine Tagesansicht.

Auf dem Desktop steht unter dem Datum eine Leiste für Montag bis Freitag und darunter eine kurze Liste des gewählten Tags. Auf dem iPhone gibt es dieselbe Liste unter dem Datum, ohne Leiste.

Die Liste ist nur zum Nachschauen: Ticketname und Stunden. Aktivität, Kommentar, Bearbeiten und Löschen gehören nicht dazu. Dieselbe Buchung auf demselben Ticket bleibt eine eigene Zeile, wenn es zwei Einträge sind.

## Verhalten

Das Datum des ausgewählten Tickets steuert Leiste und Liste. Heute, Gestern und der Kalender bleiben die bisherige Datumswahl und schreiben dasselbe Datum.

Ohne ausgewähltes Ticket ist die Karte ausgeblendet, zusammen mit dem Formular.

Die Leiste zeigt Montag bis Freitag der Woche, in der das Datum liegt. Jede Zelle zeigt den kurzen Wochentag und die Summe, zum Beispiel `Mi 7,5 h`. Der gewählte Werktag ist markiert. Ein Klick setzt das Buchungsdatum.

Die Pfeile springen sieben Tage und behalten den Wochentag. Von einem Mittwoch geht es auf den Mittwoch davor oder danach, auch wenn der Ausgangstag ein Samstag ist.

Samstag und Sonntag bleiben über den Kalender wählbar. Die Leiste zeigt dann weiterhin Montag bis Freitag dieser Woche, ohne markierte Zelle. Liegen am Samstag oder Sonntag Stunden, steht unter der Leiste ein Hinweis nur für diese Tage, zum Beispiel `Sa 2 h`. Ein Tag ohne Stunden erscheint nicht im Hinweis.

Die Liste ersetzt auf dem Desktop die Karte „Heute gebucht“. Die Überschrift ist das gewählte Datum mit Wochentag, daneben die Tagessumme. Darunter steht eine Zeile pro Buchung: `#123 · Ticketname` und die Stunden. Ist nichts gebucht, sagt der Text, dass der Tag noch leer ist. Nach einer erfolgreichen Buchung aktualisieren sich Liste und Leiste sofort.

Datum und Stunden folgen der Oberflächensprache, über die bestehenden Formate.

Die Stunden in der Seitenleiste zählen weiter nur den heutigen Tag. Der iPhone-Reiter „Heute“ bleibt unverändert, inklusive Bearbeiten und Löschen der heutigen Einträge. Weg fällt nur das Bearbeiten und Löschen auf der Desktop-Buchungskarte, weil diese Karte zur Tagesliste wird.

## Daten

Ein Abruf lädt Montag bis Sonntag der sichtbaren Woche über den bestehenden `GetMyTimeEntriesAsync`. Wechselt das Datum innerhalb dieser Woche, gibt es keinen neuen Abruf. Pfeil, Kalender oder ein anderes Ticket mit einem Datum außerhalb der geladenen Woche laden genau diese neue Woche. Ein anderes Ticket mit einem Datum in derselben Woche filtert nur neu.

Der Ticketname kommt aus dem gespeicherten Ticket, sonst aus der Buchung, sonst nur die Nummer. Sortiert wird nach Stunden absteigend, dann nach Ticketnummer. Die Summen in Leiste, Hinweis und Überschrift sind die Summe dieser Buchungen.

Nach dem Buchen wird dieselbe Woche neu geladen. Der bisherige Abruf für die heutigen Stunden der Seitenleiste und des iPhone-Reiters „Heute“ bleibt daneben bestehen.

Schlägt der Wochenabruf fehl, bleibt das Formular benutzbar. Eine schon geladene Woche bleibt stehen, dazu eine kurze Fehlermeldung. Ist noch nichts geladen, ist die Liste leer. Ein Verbindungswechsel verwirft die Woche. Der Demo-Modus nutzt denselben Abruf, ohne eigenen Pfad.

## Grenzen

Nicht in diesem Schritt: eine Tagesansicht in der Auswertung, Aktivität oder Kommentar in der Liste, Bearbeiten oder Löschen auf der Buchungskarte, eine Wochenleiste auf dem iPhone.

## Tests

- Mittwoch zeigt nur die Buchungen dieses Tags, und die Leiste markiert Mittwoch.
- Ein Pfeil springt sieben Tage, behält den Wochentag und lädt die neue Woche einmal. Ein anderer Tag in der geladenen Woche löst keinen weiteren Abruf aus.
- Samstag zeigt die Montag-bis-Freitag-Leiste dieser Woche und den Wochenend-Hinweis, wenn dort Stunden liegen. Ohne Wochenendstunden gibt es keinen Hinweis.
- Ein leerer Tag zeigt den leeren Text.
- Nach dem Buchen erscheint die neue Zeile, und die Summe stimmt.
- Ein fehlgeschlagener Abruf lässt die letzte Woche stehen. Das Formular bleibt benutzbar.
- Datum und Stunden folgen der Sprache.
- Der Ticketname kommt aus dem Cache, sonst aus der Buchung, sonst als Nummer.
- Die iPhone-Buchungsansicht bindet die Tagesliste und enthält keine Wochenleiste.

Die Tests, die Bearbeiten und Löschen auf der Desktop-Buchungskarte erwarten, werden angepasst. Der iPhone-Reiter „Heute“ behält seine bestehenden Tests.
