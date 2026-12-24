#!/usr/bin/perl
# A fake Model Almanac portal for the demo (deploy/demo/demo.sh, DEMO_STATES=library): the master's publisher
# (src/MirbadLLM.Orchestration/Benchmarking/AlmanacPublisher.cs) is pointed at it on the container's loopback, so the demo
# never reaches the real portal. It answers the calls the publisher makes, from files in <answers>:
#
#   POST   /api/benchmarks/pair                   200: any invitation pairs
#   GET    /api/benchmarks/receipt/<key>          the file <answers>/<key>: a receipt (200), or a status code alone
#                                                 (e.g. 503, so the page reads "Not checked"); no file is 404
#   POST   /api/benchmarks[/<id>/revisions]       201 and a new id; a first publication's receipt is saved under its
#                                                 Idempotency-Key (the key of its source), a revision updates the receipt
#   DELETE /api/benchmarks/<id>[/revisions]       204; the receipt that names <id> reads withdrawn
#   anything else                                 404
#
#   perl portal.pl <port> <answers>
# Plain perl-base (the image has no python, curl or netcat), one request at a time.
use strict;
use warnings;
use IO::Socket::INET;

my ($port, $dir) = @ARGV;
die "usage: portal.pl <port> <answers>\n" unless $port && $dir;
my $server = IO::Socket::INET->new(LocalAddr => '127.0.0.1', LocalPort => $port, Listen => 16, ReuseAddr => 1)
    or die "portal: cannot listen on 127.0.0.1:$port: $!\n";
$| = 1;
my $guid = qr/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/;

sub slurp { open my $f, '<', $_[0] or return undef; local $/; my $s = <$f>; close $f; return $s; }
sub spit { open my $f, '>', "$_[0].tmp" or die "portal: $!\n"; print $f $_[1]; close $f; rename "$_[0].tmp", $_[0]; }
sub receipts { opendir my $d, $dir or return (); my @k = grep { /^[0-9a-f]{64}$/ } readdir $d; closedir $d; return @k; }
sub new_id { return join '-', map { join '', map { sprintf '%x', int rand 16 } 1 .. $_ } 8, 4, 4, 4, 12; }

sub answer {
    my ($method, $path, $key) = @_;
    return (200, '{}') if $method eq 'POST' && $path eq '/api/benchmarks/pair';
    if ($method eq 'GET' && $path =~ m{^/api/benchmarks/receipt/([0-9a-f]{64})$}) {
        my $receipt = slurp("$dir/$1");
        return (404, '{}') unless defined $receipt;
        return $receipt =~ /^\s*(\d{3})\s*$/ ? ($1, '{}') : (200, $receipt);
    }
    if ($method eq 'POST' && $path =~ m{^/api/benchmarks(?:/($guid)/revisions)?$}) {
        my ($prior, $id) = ($1, new_id());
        if ($prior) {
            for my $k (receipts()) {
                my $r = slurp("$dir/$k") // '';
                my ($first) = $r =~ /"id":"($guid)"/;
                spit("$dir/$k", qq({"id":"$first","withdrawn":0,"currentId":"$id"})) if $first && $r =~ /\Q$prior\E/;
            }
        } elsif ($key =~ /^[0-9a-f]{64}$/) {
            my $r = slurp("$dir/$key") // '';
            return (201, qq({"id":"$1"})) if $r =~ /"id":"($guid)","withdrawn":0/;
            spit("$dir/$key", qq({"id":"$id","withdrawn":0}));
        }
        return (201, qq({"id":"$id"}));
    }
    if ($method eq 'DELETE' && $path =~ m{^/api/benchmarks/($guid)(?:/revisions)?$}) {
        my $id = $1;
        for my $k (receipts()) {
            my $r = slurp("$dir/$k") // '';
            (my $w = $r) =~ s/"withdrawn":0/"withdrawn":1/;
            spit("$dir/$k", $w) if $r =~ /\Q$id\E/ && $w ne $r;
        }
        return (204, '');
    }
    return (404, '{}');
}

while (my $client = $server->accept) {
    my $request = <$client>;
    next unless defined $request;
    my ($method, $path) = $request =~ m{^(\S+) (\S+)};
    my ($length, $key) = (0, '');
    while (my $header = <$client>) {
        last if $header =~ /^\r?\n$/;
        $length = $1 if $header =~ /^Content-Length:\s*(\d+)/i;
        $key = lc $1 if $header =~ /^Idempotency-Key:\s*(\S+)/i;
    }
    my $body = '';
    read($client, $body, $length) if $length;
    my ($status, $content) = answer($method // '', $path // '', $key);
    print "$method $path $status\n";
    print $client "HTTP/1.1 $status Demo\r\nContent-Type: application/json\r\nContent-Length: " . length($content) .
        "\r\nConnection: close\r\n\r\n$content";
    close $client;
}
