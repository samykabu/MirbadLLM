#!/usr/bin/perl
# A fake mirbadllm-hostd for the demo (deploy/demo/demo.sh, DEMO_STATES=operate): the node demo-edge's agent manages host
# services through it (Agent:ManageSystemdUnits, Agent:HostdSocket) instead of a real hostd and systemd, so the Services
# screens show managed and discovered services without touching anything on the host. It answers the calls the agent's
# HostAgentClient makes (src/MirbadLLM.NodeRuntime/HostAgentClient.cs) the way the real one does
# (src/MirbadLLM.HostAgent/HostAgentApi.cs: the deny list first, then the whitelist, then the typed confirmation):
#
#   GET    /services[?include=all]                    the managed units [and every discovered one]
#   POST   /services/<name>/start|stop|restart        the unit's new state (stop and restart of a protected unit need
#   POST   /services/<name>/autostart {"enabled":..}  ?confirm=<name>, as does turning its autostart off)
#   POST   /whitelist {"unit","displayName","protected","confirm"}   manages a discovered unit (confirm = its name)
#   PATCH  /whitelist/<name> {"displayName","protected","confirm"}   unprotecting needs confirm = its name
#   DELETE /whitelist/<name>                          stops managing it: it is discovered again
#   anything else                                     404 (no GPU process list, no backup mount)
#
# Every unit is made up and the state lives in this process: a start sets "running" and nothing runs.
#
#   perl hostd.pl <socket>
# Plain perl-base (the image has no python, curl or netcat), one request at a time.
use strict;
use warnings;
use IO::Socket::UNIX;

my ($path) = @ARGV;
die "usage: hostd.pl <socket>\n" unless $path;
unlink $path;
my $server = IO::Socket::UNIX->new(Type => SOCK_STREAM(), Local => $path, Listen => 16)
    or die "hostd: cannot listen on $path: $!\n";
$| = 1;
my ($GiB, $MiB, $now) = (1024 ** 3, 1024 ** 2, time);

# name, display name, description, protected, risk, state, autostart, up since (seconds ago), memory, GPU memory
sub unit {
    my ($name, $display, $description, $protected, $risk, $state, $enabled, $ago, $memory, $gpu) = @_;
    my $u = { name => $name, unit => "$name.service", display => $display, description => $description, protected => $protected,
        risk => $risk, file => $enabled ? 'enabled' : 'disabled', memory0 => $memory, gpu0 => $gpu };
    set_state($u, $state, $ago);
    return $u;
}
sub set_state {
    my ($u, $state, $ago) = @_;
    my $up = $state eq 'running';
    $u->{active} = $up ? 'active' : $state eq 'failed' ? 'failed' : 'inactive';
    $u->{sub} = $up ? 'running' : $state eq 'failed' ? 'failed' : 'dead';
    $u->{pid} = $up ? 1000 + int(rand 30000) : undef;
    $u->{since} = $up ? time - ($ago // 0) : undef;
    $u->{memory} = $up ? $u->{memory0} : undef;
    $u->{gpu} = $up ? $u->{gpu0} : undef;
}

my @managed = (
    unit('comfyui', 'ComfyUI', 'ComfyUI image generation', 0, undef, 'running', 1, 3 * 86400 + 7380, int(3.1 * $GiB), int(6.4 * $GiB)),
    unit('ollama', 'Ollama', 'Ollama model server', 0, undef, 'failed', 1, 0, int(1.2 * $GiB), int(4.8 * $GiB)),
    unit('open-webui', 'Open WebUI', 'Open WebUI chat front end', 1, 'People on the team use it to chat with the models.', 'running', 1,
        9 * 86400 + 1260, int(0.8 * $GiB), undef),
    unit('jupyter', 'JupyterLab', 'JupyterLab notebook server', 0, undef, 'stopped', 0, 0, int(0.6 * $GiB), undef),
);
# Found on the host and not managed: nginx can be added; ssh and docker match the deny list.
my @others = (
    unit('nginx', undef, 'A high performance web server and a reverse proxy server', 0, undef, 'running', 1, 12 * 86400, 46 * $MiB, undef),
    unit('ssh', undef, 'OpenBSD Secure Shell server', 0, undef, 'running', 1, 12 * 86400, 7 * $MiB, undef),
    unit('docker', undef, 'Docker Application Container Engine', 0, undef, 'running', 1, 12 * 86400, 160 * $MiB, undef),
);
my @deny = ('ssh*', 'sshd*', 'systemd-*', 'dbus*', 'docker*', 'containerd*', 'NetworkManager*', 'cron*', 'nvidia-persistenced*');

sub str { my $s = shift; return 'null' unless defined $s; $s =~ s/(["\\])/\\$1/g; return qq("$s"); }
sub num { return defined $_[0] ? int($_[0]) : 'null'; }
sub bool { return $_[0] ? 'true' : 'false'; }
sub denied_by {
    my $unit = shift;
    for my $p (@deny) { (my $re = quotemeta $p) =~ s/\\\*/.*/g; return $p if $unit =~ /^$re$/; }
    return undef;
}
sub fields {
    my $u = shift;
    return sprintf '"name":%s,"unit":%s,"scope":"system","user":null,"description":%s,"activeState":%s,"subState":%s,'
        . '"unitFileState":%s,"activeSinceUnix":%s,"memoryBytes":%s,"gpuMemoryBytes":%s', str($u->{name}), str($u->{unit}),
        str($u->{description}), str($u->{active}), str($u->{sub}), str($u->{file}), num($u->{since}), num($u->{memory}), num($u->{gpu});
}
sub status {
    my $u = shift;
    return sprintf '{%s,"displayName":%s,"protected":%s,"risk":%s,"mainPid":%s,"error":null}', fields($u), str($u->{display}),
        bool($u->{protected}), str($u->{risk}), num($u->{pid});
}
sub discovered {
    my ($u, $managed) = @_;
    my $by = $managed ? undef : denied_by($u->{unit});
    return sprintf '{%s,"managed":%s,"denied":%s,"deniedBy":%s}', fields($u), bool($managed), bool($by), str($by);
}
sub find { my ($list, $name) = @_; my ($u) = grep { $_->{name} eq $name } @$list; return $u; }
sub field { my ($body, $key) = @_; return $body =~ /"$key"\s*:\s*(?:"((?:[^"\\]|\\.)*)"|(true|false|null))/ ? ($1 // $2) : undef; }
sub error { my ($status, $code, $message) = @_; return ($status, sprintf '{"error":%s,"code":"%s"}', str($message), $code); }

sub answer {
    my ($method, $path, $query, $body) = @_;
    my ($confirm) = $query =~ /(?:^|&)confirm=([^&]*)/;
    $confirm =~ s/%([0-9A-Fa-f]{2})/chr hex $1/ge if defined $confirm;
    if ($method eq 'GET' && $path eq '/services') {
        my $list = join ',', map { status($_) } @managed;
        return (200, qq({"services":[$list]})) unless ($query // '') =~ /(?:^|&)include=all(?:&|$)/;
        my $found = join ',', (map { discovered($_, 1) } @managed), map { discovered($_, 0) } @others;
        my $patterns = join ',', map { str($_) } @deny;
        return (200, qq({"services":[$list],"discovered":[$found],"discoveryErrors":[],"denyPatterns":[$patterns]}));
    }
    if ($method eq 'POST' && $path =~ m{^/services/([^/]+)/(start|stop|restart|autostart)$}) {
        my ($name, $action) = ($1, $2);
        my $u = find(\@managed, $name) or return error(404, 'not-found', "'$name' is not in the host agent's whitelist.");
        if ($action eq 'autostart') {
            my $enabled = field($body, 'enabled') // '';
            return error(400, 'invalid', 'Body must be {"enabled": true|false}.') unless $enabled =~ /^(true|false)$/;
            return error(403, 'confirm', "'$name' is protected: confirm with its name to disable it at boot.")
                if $u->{protected} && $enabled eq 'false' && ($confirm // '') ne $name;
            $u->{file} = $enabled eq 'true' ? 'enabled' : 'disabled';
            return (200, status($u));
        }
        return error(403, 'confirm', "'$name' is protected: confirm with its name to $action it.")
            if $u->{protected} && $action ne 'start' && ($confirm // '') ne $name;
        set_state($u, $action eq 'stop' ? 'stopped' : 'running', 0);
        return (200, status($u));
    }
    if ($method eq 'POST' && $path eq '/whitelist') {
        my $unit = field($body, 'unit') // '';
        (my $name = $unit) =~ s/\.service$//;
        my $by = denied_by($unit);
        return error(403, 'denied', "$unit is a system service (matches '$by') and cannot be managed.") if $by;
        return error(409, 'exists', "The name '$name' is already used by another managed service.") if find(\@managed, $name);
        return error(403, 'confirm', "Confirm with the service name '$name' to manage it.") if (field($body, 'confirm') // '') ne $name;
        my $u = find(\@others, $name) or return error(404, 'not-found', "$unit is not a loaded service with a unit file.");
        @others = grep { $_ != $u } @others;
        my $display = field($body, 'displayName');
        $u->{display} = defined $display && $display ne '' ? $display : $name;
        $u->{protected} = (field($body, 'protected') // '') eq 'true';
        push @managed, $u;
        return (200, status($u));
    }
    if ($path =~ m{^/whitelist/([^/]+)$}) {
        my $name = $1;
        my $u = find(\@managed, $name) or return error(404, 'not-found', "'$name' is not in the host agent's whitelist.");
        if ($method eq 'PATCH') {
            my ($display, $protected) = (field($body, 'displayName'), field($body, 'protected'));
            return error(403, 'confirm', "'$name' is protected: confirm with its name to unprotect it.")
                if $u->{protected} && ($protected // '') eq 'false' && (field($body, 'confirm') // '') ne $name;
            $u->{display} = $display if defined $display && $display ne '' && $display ne 'null';
            $u->{protected} = $protected eq 'true' if defined $protected && $protected ne 'null';
            return (200, status($u));
        }
        if ($method eq 'DELETE') {
            @managed = grep { $_ != $u } @managed;
            push @others, $u;
            return (200, qq({"removed":"$name"}));
        }
    }
    return (200, '{"status":"ok"}') if $method eq 'GET' && $path eq '/healthz';
    return error(404, 'not-found', 'The demo host agent has no such route.');
}

while (my $client = $server->accept) {
    my $request = <$client>;
    next unless defined $request;
    my ($method, $target) = $request =~ m{^(\S+) (\S+)};
    my ($path, $query) = split /\?/, $target // '', 2;
    my ($length, $chunked) = (0, 0);
    while (my $header = <$client>) {
        last if $header =~ /^\r?\n$/;
        $length = $1 if $header =~ /^Content-Length:\s*(\d+)/i;
        $chunked = 1 if $header =~ /^Transfer-Encoding:\s*chunked/i;
    }
    my $body = '';
    if ($chunked) { # the agent's JSON bodies have no length up front
        while (my $size = <$client>) {
            $size = hex(($size =~ /^([0-9A-Fa-f]+)/)[0] // 0);
            last unless $size;
            read($client, my $chunk, $size);
            $body .= $chunk;
            <$client>;
        }
        while (my $trailer = <$client>) { last if $trailer =~ /^\r?\n$/; }
    } elsif ($length) {
        read($client, $body, $length);
    }
    my ($status, $content) = answer($method // '', $path // '', $query // '', $body);
    print "$method $target $status\n" unless $path eq '/gpu-processes'; # asked every few seconds
    print $client "HTTP/1.1 $status Demo\r\nContent-Type: application/json\r\nContent-Length: " . length($content) .
        "\r\nConnection: close\r\n\r\n$content";
    close $client;
}
